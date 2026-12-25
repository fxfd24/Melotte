using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    // Both Vosk and the small Russian model are Apache-2.0. Only an explicit
    // install request contacts the upstream hosts. Recognition uses local files.
    internal static class VoicePack {
        const string Engine="vosk-win64-0.3.45", Russian="vosk-model-small-ru-0.22";
        const string EngineUrl="https://github.com/alphacep/vosk-api/releases/download/v0.3.45/"+Engine+".zip";
        const string ModelUrl="https://alphacephei.com/vosk/models/"+Russian+".zip";
        const string EngineHash="F1DCC9CCA460630F81EA8F71794F69C80BED6556D2A4E6237B5785E1D2DFF34B";
        const string ModelHash="961D5FF98A17F4AA6DE69864D0AA71FA5BAC682301D2B5D17A3F24C5C99A46D4";
        const int EngineSize=14882445, ModelSize=46236750;
        static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitIsland","voice");
        public static readonly string DllFolder=Path.Combine(Root,"bin");
        public static readonly string ModelFolder=Path.Combine(Root,"model");
        static readonly SemaphoreSlim Gate=new SemaphoreSlim(1,1);
        static volatile bool repairNeeded;

        static readonly Dictionary<string,string> Hashes=new Dictionary<string,string> {
            {"libvosk.dll","9331C2F6A32CF77141AF27C9750E79532718F51BBC2E3CEA3C60F14CA4251E4E"},
            {"libstdc++-6.dll","A1D96A848A567D7657E152CFE92E2FD62DA412968CC11EC8BDB04BF20EBC5747"},
            {"libwinpthread-1.dll","92CAEB8A4EA281C674003462A233F3B445B685B0A6F93EB11254FEDA2DDA9CDE"},
            {"libgcc_s_seh-1.dll","201BF8A54EBB490F93EA4BEB20740A483BF67036B90B5720F32D0C746A72D1E9"}
        };
        // Only these literal paths are ever written. No paths from the ZIP are
        // combined with the destination, even after verification of the archive.
        static readonly Dictionary<string,int> Files=new Dictionary<string,int> {
            {"bin/libvosk.dll",26447872},{"bin/libstdc++-6.dll",26619146},
            {"bin/libwinpthread-1.dll",366907},{"bin/libgcc_s_seh-1.dll",606425},
            {"model/graph/phones/word_boundary.int",2166},{"model/graph/Gr.fst",32288259},
            {"model/graph/HCLr.fst",32993810},{"model/graph/disambig_tid.int",25},
            {"model/am/final.mdl",15862383},{"model/README",660},
            {"model/conf/model.conf",289},{"model/conf/mfcc.conf",131},
            {"model/ivector/final.dubm",168048},{"model/ivector/global_cmvn.stats",1077},
            {"model/ivector/final.ie",9927287},{"model/ivector/final.mat",44975},
            {"model/ivector/splice.conf",35},{"model/ivector/online_cmvn.conf",95}
        };

        public static bool Ready {
            get {
                try {
                    if (repairNeeded || !Directory.Exists(Root)) return false;
                    foreach (var item in Files) {
                        var file=new FileInfo(Path.Combine(Root,item.Key));
                        if (!file.Exists || file.Length!=item.Value || (file.Attributes&FileAttributes.ReparsePoint)!=0)
                            return false;
                    }
                    return true;
                } catch (IOException) {return false;}
                catch (UnauthorizedAccessException) {return false;}
            }
        }

        static void Verify(Stream input,string expected) {
            using (var sha=new SHA256Cng()) {
                string hash=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
                if (!String.Equals(hash,expected,StringComparison.Ordinal))
                    throw new InvalidDataException("Голосовой пакет повреждён");
            }
        }

        // Run on the recognition worker before loading native code.
        public static void VerifyLibraries(string folder=null) {
            folder=folder??DllFolder;
            try {
                foreach (var pair in Hashes)
                    using (var input=File.OpenRead(Path.Combine(folder,pair.Key)))
                        Verify(input,pair.Value);
            } catch (InvalidDataException) {
                if (String.Equals(folder,DllFolder,StringComparison.OrdinalIgnoreCase)) repairNeeded=true;
                throw;
            }
        }

        static void Report(IProgress<string> progress,string label) {
            if (progress!=null) progress.Report(label);
        }

        public static Task InstallAsync(IProgress<string> progress,CancellationToken token) {
            return Task.Run(delegate {
                Gate.Wait(token);
                try {
                    token.ThrowIfCancellationRequested();
                    if (Ready) {
                        try {VerifyLibraries();return;}
                        catch (InvalidDataException) { } // Repair modified binaries.
                    }
                    Install(progress,token);
                } finally {Gate.Release();}
            },token);
        }

        static void Install(IProgress<string> progress,CancellationToken token) {
            // Legacy .NET Framework hosts can default to TLS 1.0.
            if ((int)ServicePointManager.SecurityProtocol!=0)
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            string stage=Path.Combine(Root,".install-"+Guid.NewGuid().ToString("N"));
            string zip=Path.Combine(stage,"package.zip");
            EnsureFolder(Root);
            EnsureFolder(stage);
            try {
                Report(progress,"Загрузка 0%");
                Download(EngineUrl,zip,0,EngineSize,progress,token);
                Extract(zip,Engine,EngineHash,stage,token);
                File.Delete(zip);
                Download(ModelUrl,zip,EngineSize,ModelSize,progress,token);
                Report(progress,"Проверка…");
                Extract(zip,Russian,ModelHash,stage,token);
                VerifyLibraries(Path.Combine(stage,"bin"));
                token.ThrowIfCancellationRequested();
                Report(progress,"Установка…");
                // Publish only verified files, leaving other user data alone.
                foreach (var file in Files.Keys) {
                    string from=Path.Combine(stage,file),to=Path.Combine(Root,file);
                    EnsureFolder(Path.GetDirectoryName(to));
                    if (File.Exists(to)) File.Replace(from,to,null);
                    else File.Move(from,to);
                }
                repairNeeded=false;
            } catch (WebException e) {
                token.ThrowIfCancellationRequested();
                throw new IOException("Не удалось скачать пакет. Проверь интернет",e);
            } catch (IOException) {
                token.ThrowIfCancellationRequested();
                throw;
            } finally {
                try {Directory.Delete(stage,true);}
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static void EnsureFolder(string path) {
            if (!String.Equals(path,Root,StringComparison.OrdinalIgnoreCase)) {
                if (path==null || !path.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Недоступна папка голосового пакета");
                EnsureFolder(Path.GetDirectoryName(path));
            }
            if ((Directory.CreateDirectory(path).Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Папка голосового пакета перенаправлена");
        }

        static void Download(string url,string path,int previous,int expected,IProgress<string> progress,CancellationToken token) {
            token.ThrowIfCancellationRequested();
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.UserAgent="Atleyra/"+ReleaseInfo.Version;
            request.Timeout=request.ReadWriteTimeout=45000;
            using (token.Register(request.Abort))
            using (var response=(HttpWebResponse)request.GetResponse()) {
                if (response.ResponseUri.Scheme!=Uri.UriSchemeHttps || response.StatusCode!=HttpStatusCode.OK ||
                    (response.ContentLength>=0 && response.ContentLength!=expected))
                    throw new InvalidDataException("Неожиданный ответ сервера Vosk");
                int percent=-1;
                using (var input=response.GetResponseStream())
                using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                    Copy(input,output,expected,token,delegate(int bytes) {
                        int value=(int)((previous+bytes)*100L/(EngineSize+ModelSize));
                        if (percent!=value) Report(progress,"Загрузка "+value+"%");
                        percent=value;
                    });
            }
        }

        static void Extract(string path,string package,string expected,string stage,CancellationToken token) {
            string prefix=package==Engine?"bin/":"model/";
            using (var input=File.OpenRead(path)) {
                Verify(input,expected);
                input.Position=0;
                using (var zip=new ZipArchive(input,ZipArchiveMode.Read)) {
                    foreach (var item in Files) {
                        if (!item.Key.StartsWith(prefix,StringComparison.Ordinal)) continue;
                        token.ThrowIfCancellationRequested();
                        var entry=zip.GetEntry(package+"/"+item.Key.Substring(prefix.Length));
                        if (entry==null || entry.Length!=item.Value)
                            throw new InvalidDataException("В архиве Vosk отсутствует нужный файл");
                        string target=Path.Combine(stage,item.Key);
                        EnsureFolder(Path.GetDirectoryName(target));
                        using (var data=entry.Open())
                        using (var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))
                            Copy(data,output,item.Value,token,null);
                    }
                }
            }
        }

        static void Copy(Stream input,Stream output,int expected,CancellationToken token,Action<int> progress) {
            byte[] buffer=new byte[65536];
            int total=0,n;
            while ((n=input.Read(buffer,0,buffer.Length))>0) {
                token.ThrowIfCancellationRequested();
                total+=n;
                if (total>expected) throw new InvalidDataException("Размер файла Vosk не совпадает");
                output.Write(buffer,0,n);
                if (progress!=null) progress(total);
            }
            if (total!=expected) throw new InvalidDataException("Файл Vosk загружен не полностью");
        }
    }
}
