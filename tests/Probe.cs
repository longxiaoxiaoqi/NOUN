using System;
using System.Linq;

namespace Noun
{
    class Probe
    {
        public static void Main(string[] args)
        {
            var p = new Preferences();
            var e = new Engine(p, true);
            var log = new LogReader(p.Root);
            var events = log.Poll();
            foreach (var item in events)
                e.Accept(item, false);
            if (args.Length > 0)
                Console.WriteLine("Matches independent total: " + (e.Total == long.Parse(System.IO.File.ReadAllText(args[0]))));
            Console.WriteLine("files={0}, frames={1}, errors={2}, hasUsage={3}, 5h={4}, 7d={5}, samples={6}, extra reads={7}, CLI available={8}", log.Files, events.Count, log.Errors, e.Total > 0, e.Data.Five.Seen > 0, e.Data.Week.Seen > 0, e.Data.Samples.Count, log.Poll().Count, Rpc.Find(p) != null);
        }
    }
}
