using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace Orbit {
    sealed class FeatureNote {
        public string title {get;set;}
        public string body {get;set;}
        public string example {get;set;}
        public string media {get;set;}
        public string alt {get;set;}
    }
    sealed class News {
        public string version {get;set;}
        public string date {get;set;}
        public string title {get;set;}
        public string summary {get;set;}
        public FeatureNote[] highlights {get;set;}
        public string[] fixes {get;set;}
        public static readonly News Installed=Embedded.Json<News>("Notes");
        public static BitmapSource[] Images(Stream stream,int index,bool still=false) {
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)) {
                if(zip.Entries.Count>128) throw new InvalidDataException();
                return zip.Entries.Where(e=>e.Name.StartsWith(index+"-") && e.Name.EndsWith(".jpg")).OrderBy(e=>e.Name).Take(still?1:32)
                    .Select(entry=>{
                        if(entry.Length>524288) throw new InvalidDataException();
                        using(var source=entry.Open())
                        using(var copy=new MemoryStream()) {
                            source.CopyTo(copy);copy.Position=0;
                            var image=new BitmapImage();
                            image.BeginInit();image.StreamSource=copy;image.CacheOption=BitmapCacheOption.OnLoad;
                            image.DecodePixelWidth=still?340:600;image.EndInit();
                            image.Freeze();return (BitmapSource)image;
                        }
                    }).ToArray();
            }
        }
        public void Validate(string expected) {
            if(version!=expected || !Good(title,96) || !Good(summary,340) || !Good(date,10) ||
                highlights==null || highlights.Length<1 || highlights.Length>10 || fixes==null || fixes.Length>20 ||
                fixes.Any(f=>!Good(f,340)) || highlights.Any(h=>h==null || !Good(h.title,75) || !Good(h.body,520)
                    || !Good(h.example,300) || !Good(h.alt,150) || !Good(h.media,80))) throw new InvalidDataException("Некорректное описание выпуска.");
        }
        static bool Good(string value,int length) {
            return !String.IsNullOrWhiteSpace(value) && value.Length<=length && !Regex.IsMatch(value,@"[\p{C}]");
        }
    }
    sealed class Package {
        public long size {get;set;}
        public string sha256 {get;set;}
        public bool Valid(long max) {return size>0 && size<=max && sha256!=null && Regex.IsMatch(sha256,@"\A[a-f0-9]{64}\z");}
    }
    sealed class Release {
        public const string Repo="fxfd24/Melotte", Home="https://fxfd24.github.io/Melotte/";
        public const string Root="https://github.com/"+Repo+"/releases/";
        public const string Latest=Root+"latest/download/Atleyra.update.json";
        public const string Setup="Atleyra-Setup.exe",Full="Atleyra.exe",Light="Atleyra-Lite.exe",Art="Atleyra-News.zip";
#if LITE
        public const string Portable=Light;
        public static readonly bool LightEdition=true;
#else
        public const string Portable=Full;
        public static readonly bool LightEdition=false;
#endif
        public int schema {get;set;}
        public string repository {get;set;}
        public News notes {get;set;}
        public Package installer {get;set;}
        public Package portable {get;set;}
        public Package lite {get;set;}
        [ScriptIgnore] public Package PortableFile {get{return LightEdition?lite:portable;}}
        public Package art {get;set;}
        [ScriptIgnore] public string Number {get{return notes.version;}}
        [ScriptIgnore] public bool Available {get{return IsNewer(Number,ReleaseInfo.Version);}}
        [ScriptIgnore] public string DirectoryName {get{return Path.Combine(Path.GetDirectoryName(Preferences.PathName),"updates",Number);}}
        public static bool Installed {
            get {
                if(LightEdition || Distribution.Store || Distribution.Preview) return false;
                var app=System.Reflection.Assembly.GetExecutingAssembly().Location;
                var programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
                return String.Equals(app,Path.Combine(programs,"Atleyra","Atleyra.exe"),StringComparison.OrdinalIgnoreCase)
                    || String.Equals(app,Path.Combine(programs,"OrbitIsland","Orbit.exe"),StringComparison.OrdinalIgnoreCase);
            }
        }
        sealed class Envelope {
            public string payload {get;set;}
            public string signature {get;set;}
        }
        public static bool VersionNumber(string number) {
            return number!=null && Regex.IsMatch(number,@"\A(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}\z")
                && number.Split('.').All(s=>Int32.Parse(s)<=65534);
        }
        public static bool IsNewer(string next,string current) {
            return VersionNumber(next) && VersionNumber(current) && new Version(next)>new Version(current);
        }
        public static Release Check(CancellationToken cancel) {
            if(Distribution.Store) throw new InvalidOperationException();
            string key;
            using(var input=new StreamReader(Embedded.Open("UpdateKey"))) key=input.ReadToEnd();
            return ReadSigned(Transfer.Text(Latest,65536,cancel),key);
        }
        // Verify bytes before parsing the payload. Remote metadata can never supply an executable path or URL.
        public static Release ReadSigned(string json,string publicKey) {
            var serializer=new JavaScriptSerializer {MaxJsonLength=65536,RecursionLimit=10};
            var envelope=serializer.Deserialize<Envelope>(json);
            if(envelope==null || envelope.payload==null || envelope.signature==null) throw new InvalidDataException();
            byte[] data=Convert.FromBase64String(envelope.payload);
            byte[] signature=Convert.FromBase64String(envelope.signature);
            using(var rsa=new RSACng()) {
                rsa.FromXmlString(publicKey);
                if (rsa.KeySize!=3072 || !rsa.VerifyData(data,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                    throw new CryptographicException("Ошибка подписи.");
            }
            var result=serializer.Deserialize<Release>(new UTF8Encoding(false,true).GetString(data));
            if(result==null || result.schema!=1 || result.repository!=Repo || result.notes==null || !VersionNumber(result.Number) ||
                result.installer==null || result.portable==null || result.art==null || !result.installer.Valid(250*1024*1024)
                || !result.portable.Valid(200*1024*1024) || !result.art.Valid(10*1024*1024)
                || result.lite!=null && !result.lite.Valid(200*1024*1024)
                || LightEdition && result.Available && result.lite==null) throw new InvalidDataException();
            result.notes.Validate(result.Number);
            return result;
        }
        public string Fetch(string name,Action<long> progress,CancellationToken cancel) {
            if(Distribution.Store) throw new InvalidOperationException();
            var file=name==Setup?installer:name==Full?portable:name==Light?lite:name==Art?art:null;
            if(file==null || !Available) throw new InvalidDataException();
            string path=Path.Combine(DirectoryName,name);
            Transfer.Download(Root+"download/v"+Number+"/"+name,path,file.size,file.sha256,progress,cancel);
            return path;
        }
        public FileStream VerifyBinary(bool setup) {
            if(Distribution.Store) throw new InvalidOperationException();
            string name=setup?Setup:Portable;
            var expected=setup?installer:PortableFile;
            string file=Path.Combine(DirectoryName,name);
            var input=File.OpenRead(file);
            try {
                if(!Available || input.Length!=expected.size || Transfer.Digest(input,CancellationToken.None)!=expected.sha256)
                    throw new InvalidDataException();
                var info=FileVersionInfo.GetVersionInfo(file);
                if(info.ProductName!="Atleyra" || info.OriginalFilename!=name || info.FileVersion!=Number+".0")
                    throw new InvalidDataException();
                input.Position=0;
                return input;
            } catch {input.Dispose();throw;}
        }
    }
}
