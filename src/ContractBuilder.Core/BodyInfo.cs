using System;
using System.Collections.Generic;

namespace ContractBuilder.Core
{
    /// <summary>
    /// Looks up celestial bodies. The plugin supplies one backed by FlightGlobals.Bodies so
    /// modded planet packs work; the stock table below is its fallback.
    /// </summary>
    public interface IBodyInfo
    {
        /// <summary>Body name for a flightGlobalsIndex (the REF value in ORBIT nodes), or null.</summary>
        string NameFromIndex(int index);

        /// <summary>Equatorial radius in metres, or a negative number if unknown.</summary>
        double Radius(string bodyName);

        bool Exists(string bodyName);

        /// <summary>True if the body has an atmosphere (so "flying" situations are possible).</summary>
        bool HasAtmosphere(string bodyName);

        /// <summary>True if the body has an ocean (so "splashed" situations are possible).</summary>
        bool HasOcean(string bodyName);

        /// <summary>Terrain height above sea level at a spot (sea level over oceans), or NaN if unknown.</summary>
        double TerrainHeight(string bodyName, double latitude, double longitude);

        /// <summary>Gravitational parameter (GM, m³/s²), or a negative number if unknown.</summary>
        double GravParameter(string bodyName);

        /// <summary>flightGlobalsIndex of a body (the REF value in ORBIT nodes), or -1.</summary>
        int IndexOf(string bodyName);
    }

    public sealed class StockBodies : IBodyInfo
    {
        private static readonly string[] Names =
        {
            "Sun", "Kerbin", "Mun", "Minmus", "Moho", "Eve", "Duna", "Ike", "Jool",
            "Laythe", "Vall", "Bop", "Tylo", "Gilly", "Pol", "Dres", "Eeloo",
        };

        private static readonly Dictionary<string, double> Radii = new Dictionary<string, double>
        {
            { "Sun", 261600000 }, { "Kerbin", 600000 }, { "Mun", 200000 }, { "Minmus", 60000 },
            { "Moho", 250000 }, { "Eve", 700000 }, { "Duna", 320000 }, { "Ike", 130000 },
            { "Jool", 6000000 }, { "Laythe", 500000 }, { "Vall", 300000 }, { "Bop", 65000 },
            { "Tylo", 600000 }, { "Gilly", 13000 }, { "Pol", 44000 }, { "Dres", 138000 },
            { "Eeloo", 210000 },
        };

        private static readonly Dictionary<string, double> GM = new Dictionary<string, double>
        {
            { "Sun", 1.1723328e18 }, { "Kerbin", 3.5316e12 }, { "Mun", 6.5138398e10 }, { "Minmus", 1.7658e9 },
            { "Moho", 1.6860938e11 }, { "Eve", 8.1717302e12 }, { "Duna", 3.0136321e11 }, { "Ike", 1.8568369e10 },
            { "Jool", 2.82528e14 }, { "Laythe", 1.962e12 }, { "Vall", 2.074815e11 }, { "Bop", 2.4868349e9 },
            { "Tylo", 2.82528e12 }, { "Gilly", 8289449.8 }, { "Pol", 7.2170208e8 }, { "Dres", 2.1484489e10 },
            { "Eeloo", 7.4410815e10 },
        };

        public string NameFromIndex(int index)
        {
            return index >= 0 && index < Names.Length ? Names[index] : null;
        }

        public int IndexOf(string bodyName)
        {
            return bodyName == null ? -1 : Array.IndexOf(Names, bodyName);
        }

        public double GravParameter(string bodyName)
        {
            double g;
            return bodyName != null && GM.TryGetValue(bodyName, out g) ? g : -1;
        }

        public double Radius(string bodyName)
        {
            double r;
            return bodyName != null && Radii.TryGetValue(bodyName, out r) ? r : -1;
        }

        public bool Exists(string bodyName)
        {
            return bodyName != null && Radii.ContainsKey(bodyName);
        }

        private static readonly HashSet<string> Atmospheres = new HashSet<string> { "Sun", "Kerbin", "Eve", "Duna", "Jool", "Laythe" };
        private static readonly HashSet<string> Oceans = new HashSet<string> { "Kerbin", "Eve", "Laythe" };

        public bool HasAtmosphere(string bodyName)
        {
            return bodyName != null && Atmospheres.Contains(bodyName);
        }

        public bool HasOcean(string bodyName)
        {
            return bodyName != null && Oceans.Contains(bodyName);
        }

        public double TerrainHeight(string bodyName, double latitude, double longitude)
        {
            return double.NaN;
        }
    }
}
