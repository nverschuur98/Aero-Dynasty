using AeroDynasty.Core.Models;
using System.Windows.Input;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// Global modal-dialog host state - any ViewModel anywhere (Core or App layer) can push content
    /// into it via Show(...) without needing a reference back up to MainWindowViewModel. The App
    /// project's shell binds a single ModalHost overlay to this singleton at the window root, so the
    /// dialog is always centered on the window and immune to any individual page's own scrolling -
    /// unlike the old per-page Popup, which was laid out inside that page's scrollable content and
    /// could scroll out of view. This class carries no UI, same split as LoadingIndicator.
    /// </summary>
    public class ModalService : _BaseModel
    {
        //Singleton Instance
        private static ModalService _instance;
        public static ModalService Instance => _instance ?? (_instance = new ModalService());

        //Private vars
        private bool _isOpen;
        private string _title;
        private object _content;
        private bool _isLarge;

        //Public vars

        /// <summary>
        /// Whether the open modal uses the wide card (for content like the route planner) instead of
        /// the default small dialog. Reset to false by Close(), so each Show starts from the default.
        /// </summary>
        public bool IsLarge
        {
            get => _isLarge;
            private set
            {
                _isLarge = value;
                OnPropertyChanged(nameof(IsLarge));
            }
        }

        public bool IsOpen
        {
            get => _isOpen;
            private set
            {
                _isOpen = value;
                OnPropertyChanged(nameof(IsOpen));
            }
        }

        public string Title
        {
            get => _title;
            private set
            {
                _title = value;
                OnPropertyChanged(nameof(Title));
            }
        }

        /// <summary>
        /// Typically a ViewModel, resolved to its View via the app's existing DataTemplate bindings
        /// (ViewModelBindings.xaml) - same convention already used for RouteViewModel.PopupContent.
        /// </summary>
        public object Content
        {
            get => _content;
            private set
            {
                _content = value;
                OnPropertyChanged(nameof(Content));
            }
        }

        /// <summary>
        /// Bindable from the App-layer host so ModalHost (AeroDynasty.WPF) can stay generic - it
        /// invokes this on backdrop click / close button, same separation LoadingOverlay uses
        /// (generic DPs, App layer wires the specific singleton).
        /// </summary>
        public ICommand CloseCommand { get; }

        //Private Constructor
        private ModalService()
        {
            CloseCommand = new RelayCommand(Close);
        }

        // Public funcs
        public void Show(string title, object content, bool isLarge = false)
        {
            Title = title;
            Content = content;
            IsLarge = isLarge;
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
            Content = null;
            Title = null;
            IsLarge = false;
        }
    }
}
