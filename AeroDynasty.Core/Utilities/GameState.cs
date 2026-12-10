using AeroDynasty.Core.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AeroDynasty.Core.Utilities
{
    public class GameState : _BaseModel
    {
        //Singleton Instance
        private static GameState _instance;
        public static GameState Instance => _instance ?? (_instance = new GameState());

        // 1x = 1 real second per simulated day; each step doubles the speed (and halves the delay).
        private static readonly int[] _allowedSpeeds = { 1, 2, 4, 8 };
        private const int BaseTickMilliseconds = 1000;

        //Private vars
        private DateTime _currentDate;
        private bool _isPaused;
        private int _gameSpeed = 1;
        private CancellationTokenSource _pauseTokenSource;
        private List<Func<Task>> _dailyTasks;
        private List<Func<Task>> _monthlyTasks;

        //Public vars
        public DateTime CurrentDate
        {
            get => _currentDate;
            set
            {
                _currentDate = value;
                OnPropertyChanged(nameof(CurrentDate));
            }
        }
        public string FormattedCurrentDate => CurrentDate.ToString("dd-MMM-yyyy");
        public bool IsPaused
        {
            get => _isPaused;
            set
            {
                _isPaused = value;
                OnPropertyChanged(nameof(IsPaused));
            }
        }

        /// <summary>
        /// 1/2/4/8 - how many simulated days pass per real second. Read fresh at the start of every
        /// tick (see StartGameTimer), so changing it while already playing takes effect on the very
        /// next tick without needing to restart the loop.
        /// </summary>
        public int GameSpeed
        {
            get => _gameSpeed;
            set
            {
                _gameSpeed = value;
                OnPropertyChanged(nameof(GameSpeed));
            }
        }

        //Commands
        public ICommand PauseCommand { get; set; }

        /// <summary>
        /// One command for every speed button (1x/2x/4x/8x) - the CommandParameter is the target
        /// speed. Sets GameSpeed and, if the game was paused, also starts it - a speed button is both
        /// "play" and "set this speed" at once, there's no separate Play button any more.
        /// </summary>
        public ICommand SetSpeedCommand { get; set; }

        // Constructor
        private GameState()
        {
            //Init lists
            _dailyTasks = new List<Func<Task>>();
            _monthlyTasks = new List<Func<Task>>();

            SetupGameState();

            //Setup commands
            SetSpeedCommand = new RelayCommand(parameter => SetSpeed(Convert.ToInt32(parameter)));
            PauseCommand = new RelayCommand(PauseGame);
        }

        //Private funcs
        public void SetupGameState()
        {
            //Set startdate
            CurrentDate = new DateTime(1946, 1, 1);
            IsPaused = true;
            GameSpeed = 1;
        }

        private async void StartGameTimer(CancellationToken cancelToken)
        {
            while (true) // Use CancellationToken to break the loop
            {
                try
                {
                    // Times the whole tick (daily tasks + any monthly tasks below) so a slow day is
                    // visible in the log without having to correlate several tasks' own individual
                    // timings by hand - see GameTasks' own per-task GameLogger entries for the
                    // breakdown once a slow tick shows up here.
                    var tickStopwatch = Stopwatch.StartNew();

                    // GameSpeed read fresh each iteration (not captured once when the loop started),
                    // so a speed change made while already playing applies to the very next tick.
                    int tickDelayMs = BaseTickMilliseconds / Math.Max(1, GameSpeed);
                    var tasksToWait = new List<Task> { Task.Delay(tickDelayMs, cancelToken) };

                    // Add any additional tasks (daily calculations) to the list
                    tasksToWait.AddRange(_dailyTasks.Select(task => task())); // Tasks registered via RegisterDailyTask

                    // Wait for all tasks to complete
                    await Task.WhenAll(tasksToWait);

                    // Advance the game date after waiting for all tasks
                    DateTime previousDate = CurrentDate;
                    CurrentDate = previousDate.AddDays(1);

                    // Check if a new month has started - against the date just left, not a remembered
                    // month: New Game and Load Game set CurrentDate directly, so a stored value went stale
                    // and ran the monthly tasks again a day after loading (known bug #59).
                    bool isNewMonth = CurrentDate.Month != previousDate.Month;

                    if (isNewMonth)
                    {
                        await Task.Run(ExecuteMonthlyTasks);
                        // Run the monthly tasks in the background without blocking the game loop
                        //Task.Run(() => ExecuteMonthlyTasks()); ;
                    }

                    tickStopwatch.Stop();

                    // Only worth logging once it's noticeably above the normal cadence (125-1000ms,
                    // depending on GameSpeed) - avoids a log line for every single one of a year's 365 ticks.
                    if (tickStopwatch.ElapsedMilliseconds > 400)
                        GameLogger.Log($"GameState tick for {CurrentDate:yyyy-MM-dd}{(isNewMonth ? " (new month)" : "")} took {tickStopwatch.ElapsedMilliseconds} ms.");
                }
                catch (TaskCanceledException)
                {
                    // Exit the loop gracefully when cancellation is requested
                    break;
                }
            }
        }

        private async Task ExecuteMonthlyTasks()
        {
            var tasks = _monthlyTasks.Select(task => task());
            await Task.WhenAll(tasks);
        }

        //Public funcs
        public void RegisterDailyTask(Func<Task> task)
        {
            _dailyTasks.Add(task);
        }

        public void RegisterMonthlyTask(Func<Task> task)
        {
            _monthlyTasks.Add(task);
        }

        //Command handling
        private void SetSpeed(int speed)
        {
            GameSpeed = Array.IndexOf(_allowedSpeeds, speed) >= 0 ? speed : 1;

            if (IsPaused)
            {
                IsPaused = false;
                _pauseTokenSource = new CancellationTokenSource();
                StartGameTimer(_pauseTokenSource.Token);
            }
        }

        private void PauseGame()
        {
            IsPaused = true;
            _pauseTokenSource?.Cancel();
        }
    }
}
