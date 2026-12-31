// Runs the production update reader in a separate folder. Does not launch installers or change preferences.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text;
using System.Web.Script.Serialization;

namespace Orbit {
    static class ReleaseInfo {public static string Version;}
    static class Preferences {public static string PathName;}
    static class Embedded {
        public static Stream Open(string suffix){return typeof(Embedded).Assembly.GetManifestResourceStream("Orbit."+suffix);}
        public static T Json<T>(string name) {
            using(var fs=Open(name))
            using(var reader=new StreamReader(fs,Encoding.UTF8))
                return new JavaScriptSerializer().Deserialize<T>(reader.ReadToEnd());
        }
    }
    static class VerifyRelease {
        [STAThread] static int Main(string[] args) {
            Console.OutputEncoding=Encoding.UTF8;
            try {
                using(var limit=new CancellationTokenSource(TimeSpan.FromMinutes(3))) {
                    var token=limit.Token;
                    ReleaseInfo.Version=args[0];
                    Preferences.PathName=Path.Combine(args[3],"check.xml");
                    bool live=args[1]=="live";
                    var release=live?Release.Check(token):Release.ReadSigned(File.ReadAllText(args[1]),File.ReadAllText("src/update-public.xml"));
                    #if EARLY
                    if(!release.Available || release.Number!=args[2])
#else
                    if(!release.Available || release.Number!=args[2] || release.lite==null)
#endif
                        throw new InvalidDataException("Expected version "+args[2]+" with a Lite package. Received "+release.Number+".");
                    Console.WriteLine("Signed manifest OK. "+ReleaseInfo.Version+" -> "+release.Number+" · "+release.notes.title);
                    foreach(var part in new[]{Release.Setup,Release.Portable,Release.Art}) {
                        // Test the same paths used by both products, with a unique directory for this run.
                        string path=Path.Combine(release.DirectoryName,part);
                        if(live) release.Fetch(part,null,token);
                        else if(!File.Exists(path)) {
                            Directory.CreateDirectory(release.DirectoryName);
                            File.Copy(Path.Combine(Path.GetDirectoryName(args[1]),part),path);
                        }
                        if(part==Release.Art) {
                            if(!Transfer.Valid(path,release.art.size,release.art.sha256,token)) throw new InvalidDataException("Gallery checksum");
                            for(int i=0;i<release.notes.highlights.Length;i++)
                                using(var input=File.OpenRead(path)) {
#if EARLY || CURRENT
                                    var frames=News.Images(input,i);
                                    if(frames.Length<1)
#else
                                    var frames=News.Images(input,i,Release.LightEdition);
                                    if(frames.Length<1 || Release.LightEdition && frames.Length!=1)
#endif
                                        throw new InvalidDataException("Incomplete gallery");
                                }
                            Console.WriteLine("Gallery verified · "+release.notes.highlights.Length+" cards");
                        } else using(var stream=release.VerifyBinary(part==Release.Setup))
                            Console.WriteLine("Verified metadata and SHA-256 · "+part+" · "+stream.Length+" bytes");
                    }
                    return 0;
                }
            } catch(Exception ex) {Console.WriteLine(ex);return 1;}
        }
    }
}
