using AeroDynasty.Core.Models;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// Global "an operation that may take a moment is in progress" flag, for any long-running
    /// operation (save/load/new game, route demand recalculation, ...) to report itself against.
    /// The App project's shell binds a loading overlay to this singleton; this class carries no UI.
    /// </summary>
    public class LoadingIndicator : _BaseModel
    {
        //Singleton Instance
        private static LoadingIndicator _instance;
        public static LoadingIndicator Instance => _instance ?? (_instance = new LoadingIndicator());

        //Private vars
        private bool _isActive;
        private string _message;

        //Public vars
        public bool IsActive
        {
            get => _isActive;
            private set
            {
                _isActive = value;
                OnPropertyChanged(nameof(IsActive));
            }
        }

        public string Message
        {
            get => _message;
            private set
            {
                _message = value;
                OnPropertyChanged(nameof(Message));
            }
        }

        //Private Constructor
        private LoadingIndicator()
        {
        }

        // Public funcs
        public void Show(string message = "Please wait...")
        {
            Message = message;
            IsActive = true;
        }

        public void Hide()
        {
            IsActive = false;
        }
    }
}
