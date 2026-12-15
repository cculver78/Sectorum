using System;

namespace Sectorum.Models
{
    public enum LocationType
    {
        Core = 1,
        OuterRim = 2
    }

    public sealed class WorldLocation : IEquatable<WorldLocation>
    {
        public LocationType LocationType { get; }
        public int? CoreSectorNumber { get; }
        public long? OuterRimRegionID { get; }
        public int? OuterRimSectorNumber { get; }

        public bool IsInCore => LocationType == LocationType.Core;
        public bool IsInOuterRim => LocationType == LocationType.OuterRim;

        private WorldLocation(LocationType type, int? coreSector, long? regionId, int? rimSector)
        {
            LocationType = type;
            CoreSectorNumber = coreSector;
            OuterRimRegionID = regionId;
            OuterRimSectorNumber = rimSector;
        }

        public static WorldLocation Core(int sectorNumber)
        {
            return new WorldLocation(LocationType.Core, sectorNumber, null, null);
        }

        public static WorldLocation OuterRim(long regionId, int localSectorNumber)
        {
            return new WorldLocation(LocationType.OuterRim, null, regionId, localSectorNumber);
        }

        public bool Equals(WorldLocation other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return LocationType == other.LocationType &&
                   CoreSectorNumber == other.CoreSectorNumber &&
                   OuterRimRegionID == other.OuterRimRegionID &&
                   OuterRimSectorNumber == other.OuterRimSectorNumber;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as WorldLocation);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = (int)LocationType;
                hashCode = (hashCode * 397) ^ CoreSectorNumber.GetHashCode();
                hashCode = (hashCode * 397) ^ OuterRimRegionID.GetHashCode();
                hashCode = (hashCode * 397) ^ OuterRimSectorNumber.GetHashCode();
                return hashCode;
            }
        }

        public string ToDisplayString()
        {
            if (IsInCore)
                return $"Sector {CoreSectorNumber}";
            else
                return $"Outer Rim [{OuterRimRegionID}-{OuterRimSectorNumber}]";
        }

        public static bool operator ==(WorldLocation left, WorldLocation right)
        {
            if (left is null) return right is null;
            return left.Equals(right);
        }

        public static bool operator !=(WorldLocation left, WorldLocation right)
        {
            return !(left == right);
        }
    }
}
