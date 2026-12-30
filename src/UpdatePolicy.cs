using System;
using System.IO;
using Windows.Networking.Connectivity;

namespace Orbit {
    static class UpdatePolicy {
        internal static bool CanPrepare(Preferences p,string number,string prepared,bool store,bool preview) {
            return !store && !preview && !p.ReadFailed && p.AutoUpdates && p.AutoDownload &&
                Release.IsNewer(number,ReleaseInfo.Version) && number!=p.SkipVersion && number!=p.HoldDownload && number!=prepared;
        }
        internal static bool RoomFor(long size,long free) {return size>0 && free>size && free-size>=1024L*1024*1024;}
        internal static bool FreeNetwork() {
            try {
                var profile=NetworkInformation.GetInternetConnectionProfile();
                if(profile==null) return false;
                var cost=profile.GetConnectionCost();
                return cost!=null && cost.NetworkCostType==NetworkCostType.Unrestricted &&
                    !cost.Roaming && !cost.OverDataLimit && !cost.ApproachingDataLimit;
            } catch(Exception) {return false;}
        }
        internal static bool EnoughSpace(long size) {
            try {return RoomFor(size,new DriveInfo(Path.GetPathRoot(Preferences.PathName)).AvailableFreeSpace);}
            catch(Exception) {return false;}
        }
    }
}
