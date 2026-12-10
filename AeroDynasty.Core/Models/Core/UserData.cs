using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.Core
{
    public class UserData : _BaseModel
    {
        private Airline _airline { get; set; }
        public Airline Airline
        {
            get
            {
                return _airline;
            }
            set
            {
                _airline = value;
                // Set on New Game and Load Game: an order put together in another game does not carry over
                Basket.Clear();
                OnPropertyChanged(nameof(Airline));
            }
        }

        /// <summary>The aircraft order being put together, kept while moving between screens. Not saved.</summary>
        public AircraftBasket Basket { get; } = new AircraftBasket();

        /// <summary>
        /// Constructs a new user data class
        /// </summary>
        public UserData()
        {
        }
    }
}
