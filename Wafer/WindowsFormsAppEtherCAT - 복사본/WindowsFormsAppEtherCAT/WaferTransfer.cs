using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;

namespace WindowsFormsAppEtherCAT
{
    public class WaferTransfer
    {
        readonly IRobotDriver _r;
        public volatile bool Paused;
        public WaferTransfer(IRobotDriver r) { _r = r; }

        async Task Do(string msg, Func<Task> act, CancellationToken ct)
        {
            while (Paused) { ct.ThrowIfCancellationRequested(); await Task.Delay(100, ct); }
            ct.ThrowIfCancellationRequested();
            SystemLog.Add("INFO", msg);
            await act();
        }

        public async Task PickAsync(Place p, int slot, CancellationToken ct)
        {
            string n = p.ToString();
            if (Teach.IsChamber(p)) await Do(n + " 도어 열기", () => _r.DoorAsync(p, true, ct), ct);
            await Do(n + " 위치로 이동", () => _r.MoveLrAsync(Teach.Lr(p), ct), ct);
            await Do("안착 높이로 이동", () => _r.MoveUdAsync(Teach.Seat(p, slot), false, ct), ct);
            await Do("블레이드 전진", () => _r.BladeAsync(true, ct), ct);
            await Do("진공 흡기 ON", () => _r.VacuumAsync(true, ct), ct);
            await Do("웨이퍼 들어올림", () => _r.MoveUdAsync(Teach.Lift(p, slot), true, ct), ct);
            await Do("블레이드 후진", () => _r.BladeAsync(false, ct), ct);
            if (Teach.IsChamber(p)) await Do(n + " 도어 닫기", () => _r.DoorAsync(p, false, ct), ct);
        }

        public async Task PlaceAsync(Place p, int slot, CancellationToken ct)
        {
            string n = p.ToString();
            if (Teach.IsChamber(p)) await Do(n + " 도어 열기", () => _r.DoorAsync(p, true, ct), ct);
            await Do(n + " 위치로 이동", () => _r.MoveLrAsync(Teach.Lr(p), ct), ct);
            await Do("상승 높이로 이동", () => _r.MoveUdAsync(Teach.Lift(p, slot), false, ct), ct);
            await Do("블레이드 전진", () => _r.BladeAsync(true, ct), ct);
            await Do("웨이퍼 내려놓음", () => _r.MoveUdAsync(Teach.Seat(p, slot), true, ct), ct);
            await Do("진공 해제", () => _r.VacuumAsync(false, ct), ct);
            await Do("블레이드 후진", () => _r.BladeAsync(false, ct), ct);
            if (Teach.IsChamber(p)) await Do(n + " 도어 닫기", () => _r.DoorAsync(p, false, ct), ct);
        }

        public async Task TransferAsync(Place from, int fromSlot, Place to, int toSlot, CancellationToken ct)
        {
            SystemLog.Add("INFO", "이송 시작: " + from + " → " + to);
            await PickAsync(from, fromSlot, ct);
            await PlaceAsync(to, toSlot, ct);
            SystemLog.Add("INFO", "이송 완료: " + from + " → " + to);
        }
    }
}