using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsFormsAppEtherCAT
{
    public enum Place { FoupA, ChamberA, ChamberB, ChamberC, FoupB }

    public static class Teach
    {
        static readonly long[] FoupSeat = { 102379, 782378, 1432388, 2119399, 2818463 };  // 슬롯1~5 안착(하부)
        static readonly long[] FoupLift = { 302380, 982378, 1627604, 2332102, 3018457 };  // 슬롯1~5 상승
        const long ChSeat = 1017906, ChLift = 1317931;

        public static bool IsChamber(Place p)
        { return p == Place.ChamberA || p == Place.ChamberB || p == Place.ChamberC; }

        public static long Lr(Place p)
        {
            switch (p)
            {
                case Place.FoupA: return 14325;
                case Place.ChamberA: return -60179;
                case Place.ChamberB: return -190088;
                case Place.ChamberC: return -324013;
                default: return -394293;   // FoupB
            }
        }
        static int SlotIndex(int slot)
        {
            if (slot < 1 || slot > 5)
                throw new ArgumentOutOfRangeException(nameof(slot), "FOUP 슬롯은 1~5만 가능합니다.");
            return slot - 1;
        }

        public static long Seat(Place p, int slot) { return IsChamber(p) ? ChSeat : FoupSeat[SlotIndex(slot)]; }
        public static long Lift(Place p, int slot) { return IsChamber(p) ? ChLift : FoupLift[SlotIndex(slot)]; }

        // 소프트 리미트: 오타로 엉뚱한 곳에 가지 않게 하는 범위 (실제 기구 한계 아님)
        public const long UdMin = 0, UdMax = 3100000, LrMin = -420000, LrMax = 50000;
    }
}