using ContractBuilder.Core;

namespace ContractBuilder
{
    /// <summary>Celestial body lookup backed by the game's loaded planets, so planet packs work.</summary>
    public sealed class KspBodyInfo : IBodyInfo
    {
        private readonly StockBodies fallback = new StockBodies();

        private static bool HaveBodies
        {
            get { return FlightGlobals.Bodies != null && FlightGlobals.Bodies.Count > 0; }
        }

        private static CelestialBody Find(string name)
        {
            if (!HaveBodies || string.IsNullOrEmpty(name)) return null;
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && b.bodyName == name) return b;
            }
            return null;
        }

        public string NameFromIndex(int index)
        {
            if (!HaveBodies) return fallback.NameFromIndex(index);
            foreach (var b in FlightGlobals.Bodies)
            {
                if (b != null && b.flightGlobalsIndex == index) return b.bodyName;
            }
            return null;
        }

        public double Radius(string bodyName)
        {
            if (!HaveBodies) return fallback.Radius(bodyName);
            var b = Find(bodyName);
            return b != null ? b.Radius : -1;
        }

        public bool Exists(string bodyName)
        {
            return HaveBodies ? Find(bodyName) != null : fallback.Exists(bodyName);
        }

        public bool HasAtmosphere(string bodyName)
        {
            if (!HaveBodies) return fallback.HasAtmosphere(bodyName);
            var b = Find(bodyName);
            return b != null && b.atmosphere;
        }

        public bool HasOcean(string bodyName)
        {
            if (!HaveBodies) return fallback.HasOcean(bodyName);
            var b = Find(bodyName);
            return b != null && b.ocean;
        }

        public double TerrainHeight(string bodyName, double latitude, double longitude)
        {
            try
            {
                var b = Find(bodyName);
                if (b == null || b.pqsController == null) return double.NaN;
                double h = b.TerrainAltitude(latitude, longitude, true);
                return b.ocean ? System.Math.Max(h, 0.0) : h;
            }
            catch (System.Exception)
            {
                return double.NaN;
            }
        }

        public double GravParameter(string bodyName)
        {
            if (!HaveBodies) return fallback.GravParameter(bodyName);
            var b = Find(bodyName);
            return b != null ? b.gravParameter : -1;
        }

        public int IndexOf(string bodyName)
        {
            if (!HaveBodies) return fallback.IndexOf(bodyName);
            var b = Find(bodyName);
            return b != null ? b.flightGlobalsIndex : -1;
        }
    }
}
