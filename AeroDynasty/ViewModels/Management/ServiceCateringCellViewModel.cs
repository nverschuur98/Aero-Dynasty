using System;
using System.Collections.Generic;
using System.Linq;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>The catering of one cabin in one level's column.</summary>
    public class ServiceCateringCellViewModel : _BaseViewModel
    {
        private readonly Action _changed;
        private ServiceOption<CateringLevel> _selected;

        public CabinClass CabinClass { get; }

        /// <summary>A cabin the airline has not researched yet: shown as "Locked", its setting kept.</summary>
        public bool IsLocked { get; }
        public bool IsUnlocked => !IsLocked;

        public IReadOnlyList<ServiceOption<CateringLevel>> Options { get; }

        public ServiceOption<CateringLevel> Selected
        {
            get => _selected;
            set
            {
                // The dropdown reports null while its text is being cleared: that is not a choice
                bool isChoice = value != null && value != _selected;
                if (isChoice)
                    _selected = value;

                OnPropertyChanged(nameof(Selected));

                if (isChoice)
                    _changed();
            }
        }

        public ServiceCateringCellViewModel(CabinClass cabinClass, CateringLevel level, bool isLocked, Action changed)
        {
            CabinClass = cabinClass;
            IsLocked = isLocked;
            _changed = changed;

            Options = Enum.GetValues(typeof(CateringLevel)).Cast<CateringLevel>()
                .Select(l => new ServiceOption<CateringLevel>(l))
                .ToList();
            _selected = Options.First(o => o.Value == level);
        }
    }
}
