using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Orbit {
    static class Distribution {
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref uint count,IntPtr buffer);
        static bool Packaged() {
#if STORE_EDITION
            return true;
#else
            uint count=0;
            try {return GetCurrentPackageFullName(ref count,IntPtr.Zero)==122 && count>0;}
            catch(EntryPointNotFoundException) {return false;}
#endif
        }
        internal static readonly bool Store=Packaged();
#if ATLEYRA_PREVIEW
        internal static readonly bool Preview=true;
#else
        internal static readonly bool Preview=false;
#endif
#if VISION_PREVIEW && ATLEYRA_PREVIEW
        internal static string Instance {get{return ".VisionPreview";}}
        internal static string Folder {get{return "Atleyra-Vision-Preview";}}
#else
        internal static string Instance {get{return Preview?".Preview":Store?".Store":"";}}
        internal static string Folder {get{return Preview?"Atleyra-Preview":Store?"Atleyra-Store":"OrbitIsland";}}
#endif
        internal const string StoreUpdates="ms-windows-store://downloadsandupdates";
        internal static bool OpenSystemPage(bool updates) {
            try {
                Process.Start(new ProcessStartInfo(updates?StoreUpdates:"ms-settings:startupapps"){UseShellExecute=true});
                return true;
            } catch(Exception) {return false;}
        }
    }
}
