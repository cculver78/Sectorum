using System.Collections.Generic;

namespace Sectorum.Services
{
    public static class MapRoutePolicy
    {
        public static bool IsRedSectorBlocked(int sectorNumber, int remainingPathCount, int requestedDestinationSector, bool allowRedSectors)
        {
            bool isFinalRequestedDestination = requestedDestinationSector > 0
                && remainingPathCount == 1
                && sectorNumber == requestedDestinationSector;

            bool isUnapprovedFinalRedSector = remainingPathCount == 1 && !isFinalRequestedDestination;
            bool isBlockedIntermediateRedSector = remainingPathCount > 1 && !allowRedSectors;
            return isUnapprovedFinalRedSector || isBlockedIntermediateRedSector;
        }

        public static bool DoesPathTerminateAtRequestedDestination(IList<int> path, int requestedDestinationSector)
        {
            return requestedDestinationSector <= 0
                || (path != null && path.Count > 0 && path[path.Count - 1] == requestedDestinationSector);
        }
    }
}
