using System;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace AeroDynasty
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public App()
        {
            // Set culture to US globally
            Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");

            // Pre-warm the ThreadPool so it never has to throttle-inject new threads during normal
            // play. The game loop bursts a handful of Task.Run calls every single simulated day
            // (route execution batching, route demand recalculation, etc.) and then goes idle until
            // the next tick - exactly the "bursty, not sustained" load pattern the CLR ThreadPool
            // handles worst by default: when a burst needs more threads than are currently warm, it
            // injects new ones at a deliberately throttled rate (its "hill-climbing" algorithm adds
            // roughly one thread every several hundred ms, to avoid a thread-explosion under a real
            // sustained spike) - which shows up as a consistent few-hundred-ms stall on any tick that
            // needs more threads than happen to already be warm, even though the actual work each
            // burst does is trivial. Raising the floor once here means enough threads are already
            // warm from the start, so that throttled-injection path is never hit during play.
            int minThreads = Math.Max(Environment.ProcessorCount * 4, 16);
            ThreadPool.SetMinThreads(minThreads, minThreads);
        }
    }
}
