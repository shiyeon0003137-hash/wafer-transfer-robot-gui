using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using IEG3268_Dll;

namespace WindowsFormsAppEtherCAT
{
    public interface IRobotDriver
    {
        bool IsReal { get; }
        long UdPos { get; }
        long LrPos { get; }
        bool BladeForward { get; }
        bool VacuumOn { get; }
        Task HomeAsync(CancellationToken ct);
        Task MoveUdAsync(long pos, bool allowBladeForward, CancellationToken ct);
        Task MoveLrAsync(long pos, CancellationToken ct);
        Task BladeAsync(bool forward, CancellationToken ct);
        Task VacuumAsync(bool on, CancellationToken ct);
        Task DoorAsync(Place chamber, bool open, CancellationToken ct);
    }

    public static class Guard
    {
        public static void Ud(long pos, bool bladeFwd, bool allow, bool homed)
        {
            if (!homed) throw new InvalidOperationException("원점 복귀를 먼저 하세요.");
            if (pos < Teach.UdMin || pos > Teach.UdMax) throw new InvalidOperationException("상/하 목표 위치가 범위를 벗어났습니다: " + pos);
            if (bladeFwd && !allow) throw new InvalidOperationException("블레이드가 전진 상태라 상/하 이동을 막았습니다.");
        }
        public static void Lr(long pos, bool bladeFwd, bool homed)
        {
            if (!homed) throw new InvalidOperationException("원점 복귀를 먼저 하세요.");
            if (pos < Teach.LrMin || pos > Teach.LrMax) throw new InvalidOperationException("좌/우 목표 위치가 범위를 벗어났습니다: " + pos);
            if (bladeFwd) throw new InvalidOperationException("블레이드가 전진 상태라 좌/우 이동을 막았습니다.");
        }
        public static void DoorPins(Place p, out int closeCh, out int openCh)
        {
            switch (p)
            {
                case Place.ChamberA: closeCh = 4; openCh = 5; break;
                case Place.ChamberB: closeCh = 7; openCh = 8; break;
                default: closeCh = 10; openCh = 11; break;
            }
        }
    }

    // ---------------- 화면 시험용 (장비 없이 동작) ----------------
    public class SimRobotDriver : IRobotDriver
    {
        public double Speed = 1.0;
        bool _homed;
        public bool IsReal { get { return false; } }
        public long UdPos { get; private set; }
        public long LrPos { get; private set; }
        public bool BladeForward { get; private set; }
        public bool VacuumOn { get; private set; }

        async Task Glide(long from, long to, Action<long> set, CancellationToken ct)
        {
            int ms = (int)((500 + Math.Abs(to - from) / 800) / Speed);
            int steps = Math.Max(1, ms / 50);
            for (int i = 1; i <= steps; i++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(50, ct);
                set(from + (to - from) * i / steps);
            }
        }
        public async Task HomeAsync(CancellationToken ct)
        {
            if (BladeForward) throw new InvalidOperationException("블레이드가 전진 상태입니다. 후진 후 원점 복귀하세요.");
            await Glide(UdPos, 0, v => UdPos = v, ct);
            await Glide(LrPos, 0, v => LrPos = v, ct);
            _homed = true;
        }
        public async Task MoveUdAsync(long pos, bool allow, CancellationToken ct)
        { Guard.Ud(pos, BladeForward, allow, _homed); await Glide(UdPos, pos, v => UdPos = v, ct); }
        public async Task MoveLrAsync(long pos, CancellationToken ct)
        { Guard.Lr(pos, BladeForward, _homed); await Glide(LrPos, pos, v => LrPos = v, ct); }
        public async Task BladeAsync(bool forward, CancellationToken ct)
        { await Task.Delay((int)(1200 / Speed), ct); BladeForward = forward; }
        public async Task VacuumAsync(bool on, CancellationToken ct)
        { await Task.Delay((int)(300 / Speed), ct); VacuumOn = on; }
        public async Task DoorAsync(Place c, bool open, CancellationToken ct)
        { await Task.Delay((int)(1000 / Speed), ct); }
    }

    // ---------------- 실제 장비 ----------------
    public class RealRobotDriver : IRobotDriver
    {
        readonly IEG3268 _m;
        bool _homed;
        // 장비에서 확인하며 조절할 값
        const int PosTol = 2000;            // 목표 도달 허용 오차(카운트)
        const int MoveTimeoutMs = 20000, HomeTimeoutMs = 30000;
        const int BladeTimeoutMs = 4000, DoorDelayMs = 1500;
        const long JogBeforeHome = 20000;   // 교수님 주의사항: 원점 복귀 전에 상/하를 조금 운전

        public RealRobotDriver(IEG3268 m) { _m = m; }
        public bool IsReal { get { return true; } }
        public long UdPos { get { return Convert.ToInt64(_m.Axis1_is_PosData()); } }
        public long LrPos { get { return Convert.ToInt64(_m.Axis2_is_PosData()); } }
        public bool BladeForward { get { return Convert.ToBoolean(_m.Digital_Input(13)); } }
        public bool VacuumOn { get; private set; }

        static bool IsOn(object statusVal)
        {
            if (statusVal == null) return false;
            string s = statusVal.ToString().Trim();
            return s.Equals("True", StringComparison.OrdinalIgnoreCase)
                || s == "1"
                || s.StartsWith("HOME_D")
                || s.StartsWith("PP_D");
        }

        static async Task WaitUntil(Func<bool> cond, int timeoutMs, CancellationToken ct, string what)
        {
            int t0 = Environment.TickCount;
            while (!cond())
            {
                ct.ThrowIfCancellationRequested();
                if (Environment.TickCount - t0 > timeoutMs) throw new TimeoutException(what + " 시간 초과");
                await Task.Delay(50, ct);
            }
        }

        public async Task HomeAsync(CancellationToken ct)
        {
            if (BladeForward) throw new InvalidOperationException("블레이드가 전진 상태입니다. 후진 후 원점 복귀하세요.");
            _homed = true;                                            // 아래 조그 이동을 허용하기 위한 임시 값
            try
            {
                await MoveUdAsync(UdPos + JogBeforeHome, false, ct);  // 상/하를 조금 운전
                _m.Axis1_UD_Homming();                                // 상/하 먼저
                await Task.Delay(500, ct);
                await WaitUntil(() => IsOn(_m.Axis1_Status("HOME_D")), HomeTimeoutMs, ct, "상/하 원점 복귀");
                _m.Axis2_LR_Homming();                                // 그 다음 좌/우
                await Task.Delay(500, ct);
                await WaitUntil(() => IsOn(_m.Axis2_Status("HOME_D")), HomeTimeoutMs, ct, "좌/우 원점 복귀");
            }
            catch { _homed = false; throw; }
        }
        public async Task MoveUdAsync(long pos, bool allow, CancellationToken ct)
        {
            Guard.Ud(pos, BladeForward, allow, _homed);
            _m.Axis1_UD_POS_Update(pos);
            _m.Axis1_UD_Move_Send();
            await WaitUntil(() => Math.Abs(UdPos - pos) <= PosTol, MoveTimeoutMs, ct, "상/하 이동");
        }
        public async Task MoveLrAsync(long pos, CancellationToken ct)
        {
            Guard.Lr(pos, BladeForward, _homed);
            _m.Axis2_LR_POS_Update(pos);
            _m.Axis2_LR_Move_Send();
            await WaitUntil(() => Math.Abs(LrPos - pos) <= PosTol, MoveTimeoutMs, ct, "좌/우 이동");
        }
        public async Task BladeAsync(bool forward, CancellationToken ct)
        {
            _m.Digital_Output(12, forward);      // 전진 SOL
            _m.Digital_Output(13, !forward);     // 후진 SOL
            await WaitUntil(() => BladeForward == forward, BladeTimeoutMs, ct, forward ? "블레이드 전진" : "블레이드 후진");
            await Task.Delay(forward ? 300 : 1000, ct);   // 후진 센서 정보가 없어 여유 시간을 둠
        }
        public async Task VacuumAsync(bool on, CancellationToken ct)
        {
            if (on) { _m.Digital_Output(14, true); }                 // 흡기
            else
            {
                _m.Digital_Output(14, false);
                _m.Digital_Output(15, true);                         // 배기로 웨이퍼 분리
                await Task.Delay(300, ct);
                _m.Digital_Output(15, false);
            }
            VacuumOn = on;
            await Task.Delay(300, ct);
        }
        public async Task DoorAsync(Place c, bool open, CancellationToken ct)
        {
            int closeCh, openCh; Guard.DoorPins(c, out closeCh, out openCh);
            _m.Digital_Output(open ? closeCh : openCh, false);       // 반대 방향 먼저 OFF
            _m.Digital_Output(open ? openCh : closeCh, true);
            await Task.Delay(DoorDelayMs, ct);                       // 도어 센서 정보가 없어 고정 대기
        }
    }
}