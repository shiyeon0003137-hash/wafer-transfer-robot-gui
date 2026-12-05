using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsFormsAppEtherCAT
{
    public class LogEntry { public DateTime Time; public string Level, Message; }

    public static class SystemLog
    {
        public static readonly List<LogEntry> Entries = new List<LogEntry>();
        public static event Action<LogEntry> Added;

        public static void Add(string level, string msg)
        {
            var e = new LogEntry { Time = DateTime.Now, Level = level, Message = msg };
            Entries.Add(e);
            var h = Added; if (h != null) h(e);
        }
    }
}