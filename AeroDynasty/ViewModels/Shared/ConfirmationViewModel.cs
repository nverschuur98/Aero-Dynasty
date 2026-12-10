using System;
using System.Windows.Input;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// Generic "are you sure?" confirmation dialog content, meant to be shown via
    /// ModalService.Instance.Show(...). Reusable anywhere an action needs a delete/confirm modal
    /// (e.g. table row action buttons) rather than each screen building its own.
    /// </summary>
    public class ConfirmationViewModel : _BaseViewModel
    {
        // Public vars
        public string Message { get; }
        public string ConfirmLabel { get; }

        // Commands
        public ICommand ConfirmCommand { get; }
        public ICommand CancelCommand { get; }

        /// <param name="message">The question shown to the user, e.g. "Remove this airliner from the route?"</param>
        /// <param name="onConfirm">Invoked if the user confirms, before the modal closes.</param>
        /// <param name="confirmLabel">Button label for the confirming action, defaults to "Confirm".</param>
        public ConfirmationViewModel(string message, Action onConfirm, string confirmLabel = "Confirm")
        {
            Message = message;
            ConfirmLabel = confirmLabel;

            ConfirmCommand = new RelayCommand(() =>
            {
                onConfirm();
                ModalService.Instance.Close();
            });

            CancelCommand = new RelayCommand(() => ModalService.Instance.Close());
        }
    }
}
