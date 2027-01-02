using System;
using System.IO;

namespace Orbit {
    // Compiled exclusively into desktop test probes, never the distribution.
    static class LabPaths {
        internal static readonly string Scratch=Path.GetFullPath(Path.Combine("build",".checks","lab-runtime"));
        internal static string Weights {
            get {
                string path=Environment.GetEnvironmentVariable("ATLEYRA_TEST_WEIGHTS");
                if(String.IsNullOrEmpty(path)) return Path.Combine(Path.GetDirectoryName(Preferences.PathName),"models");
                if(path.Length<3 || !Char.IsLetter(path[0]) || path[1]!=':' || path[2]!='\\' && path[2]!='/')
                    throw new InvalidDataException("A local model directory is required.");
                if(new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Network)
                    throw new InvalidDataException("Use an existing local model.");
                return Path.GetFullPath(path);
            }
        }
    }
}
