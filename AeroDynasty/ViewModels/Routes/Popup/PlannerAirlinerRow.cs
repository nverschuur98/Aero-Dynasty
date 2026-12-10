using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// One airliner card in the route planner's list: who it is, its seat layout and how busy it is.
    /// <see cref="IsSelected"/> is what the card's highlight binds to; the planner owns which one is selected.
    /// </summary>
    public class PlannerAirlinerRow : _BaseViewModel
    {
        private bool _isSelected;

        public Airliner Airliner { get; }
        public string Registration => Airliner.Registration.ReturnValue;
        public string ModelName => Airliner.Model.Name;

        /// <summary>Seat layout in standard cabin letters, highest cabin first, e.g. "J24 / Y156".</summary>
        public string ConfigText => CabinClassInfo.FormatConfig(Airliner);

        /// <summary>e.g. "5 round trips / wk" and "21% busy" (busy counts its flights on every route).</summary>
        public string UsageText { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public PlannerAirlinerRow(Airliner airliner, string usageText)
        {
            Airliner = airliner;
            UsageText = usageText;
        }
    }
}
