using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace Orbit {
    sealed class RuntimePack {
        public string name {get;set;}
        public long size {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
        public string Hash {get{return digest.Substring("sha256:".Length);}}
        public static readonly RuntimePack[] All=Embedded.Json<RuntimePack[]>("Runtimes");
    }
    sealed partial class ModelStore {
        readonly string root;
        public readonly Hardware Machine;
        public ModelStore(Hardware machine,string folder=null) {
            Machine=machine;
            root=folder??Path.Combine(Path.GetDirectoryName(Preferences.PathName),"models");
        }
        public string Local(Model m,ModelFile f) {return Path.Combine(root,m.key,f.Name);}
        public string Archive(RuntimePack pack) {return Path.Combine(root,pack.name);}
        public RuntimePack Runtime(Model model) {
            return RuntimePack.All.Single(p=>p.name.Contains(Machine.OnGPU(model)?"-vulkan-":"-cpu-"));
        }
        static bool Present(string file,long size) {
            try {return File.Exists(file) && new FileInfo(file).Length==size;} catch(Exception){return false;}
        }
        public bool Ready(Model model) {
            var runtime=Runtime(model);
            var inputs=Inputs(model);
            return Present(inputs.Archive(runtime),runtime.size) && model.files.All(f=>Present(inputs.Local(model,f),f.size));
        }
        static long Progress(string file,long expected) {
            if (Present(file,expected)) return expected;
            try {return Math.Min(expected,new FileInfo(file+".part").Length);} catch(IOException){return 0;} catch(UnauthorizedAccessException){return 0;}
        }
        public long Downloaded(Model model) {
            return model.files.Sum(f=>Progress(Local(model,f),f.size));
        }
        public long Missing(Model model) {
            var pack=Runtime(model);
            return model.Size-Downloaded(model)+pack.size-Progress(Archive(pack),pack.size);
        }
        internal static bool HasSpace(long available,long remaining) {
            return remaining>=0 && available-remaining>200L*1024*1024;
        }
        public bool Space(Model model) {
            return HasSpace((long)(Machine.FreeDisk*Hardware.GiB),Missing(model));
        }
        // A second download or a missed range request may consume space after
        // the catalogue was opened. Throw before promotion and keep the part.
        void RequireSpace(long remaining) {
            var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root)));
            if(!HasSpace(drive.AvailableFreeSpace,remaining))
                throw new InvalidDataException("Загрузка на паузе. Освободи место на диске и продолжи в каталоге.");
        }
        // Action selection has different latency and accuracy requirements
        // from chat. Prefer a tested local option without a second download.
        public Model ForActions() {
            return ChooseForActions(Machine,Ready,Space);
        }
        internal static Model ChooseForActions(Hardware machine,Func<Model,bool> ready,Func<Model,bool> space) {
            var tested=new[]{"Qwen3.5-4B","Qwen3.5-2B"}.Select(Model.Find).Where(m=>m!=null).ToArray();
            var gpu=tested.Where(m=>machine.OnGPU(m) && m.Need+.5<=machine.VRam);
            var cpu=tested.Where(m=>machine.OnCPU(m) && machine.FreeRam>=m.Need+.75 &&
                (machine.Threads>=12 || m.key=="Qwen3.5-2B"));
            var usable=gpu.Concat(cpu).Distinct().ToArray();
            return usable.FirstOrDefault(ready)??usable.FirstOrDefault(space);
        }
        public void Delete(Model model) {
            if(Borrowed(model)) throw new InvalidOperationException();
            if(VisionModel.Spec.For(model)) DeleteProjector();
            foreach(var file in model.files) {
                var path=Local(model,file);
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path+".part")) File.Delete(path+".part");
            }
            var runtime=Runtime(model);
            if(!Model.All.Any(m=>Runtime(m)==runtime && Downloaded(m)>0)) {
                if(File.Exists(Archive(runtime))) File.Delete(Archive(runtime));
                if(File.Exists(Archive(runtime)+".part")) File.Delete(Archive(runtime)+".part");
            }
        }
        public void Install(Model model,IProgress<string> progress,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            if(Borrowed(model)) throw new InvalidOperationException();
            var pack=Runtime(model);
            RequireSpace(Missing(model));
            long pending=model.Size-Downloaded(model);
            progress.Report("Загрузка llama.cpp");
            Transfer.Download(pack.browser_download_url,Archive(pack),pack.size,pack.Hash,
                bytes=>{
                    RequireSpace(pending+pack.size-bytes);
                    progress.Report("llama.cpp  ·  "+(int)(100*bytes/pack.size)+"%");
                },cancel);
            long previous=0;
            foreach(var file in model.files) {
                pending-=file.size-Progress(Local(model,file),file.size);
                Transfer.Download(model.Url(file),Local(model,file),file.size,file.digest,bytes=>{
                    RequireSpace(Math.Max(0,pending)+file.size-bytes);
                    long amount=previous+bytes;
                    progress.Report(bytes==file.size?"Проверяю SHA-256…":
                        Hardware.Bytes(amount)+" из "+Hardware.Bytes(model.Size)+"  ·  "+(100*amount/model.Size)+"%");
                },cancel);
                previous+=file.size;
            }
        }
        // Keep verified weights open, denying writes/deletion until the server exits.
        public void LockWeights(Model model,List<FileStream> locks,CancellationToken cancel) {
            foreach(var file in model.files) {
                cancel.ThrowIfCancellationRequested();
                var input=File.OpenRead(Inputs(model).Local(model,file));
                locks.Add(input);
                if(input.Length!=file.size || Transfer.Digest(input,cancel)!=file.digest)
                    throw new InvalidDataException("Проверка модели не пройдена. Удали её и скачай заново.");
            }
        }
        static readonly Regex Allowed=new Regex(@"\A(?:llama-server\.exe|(?:ggml(?:-base|-vulkan|-cpu-[a-zA-Z0-9_-]+)?|libomp|llama(?:-common|-server-impl)?|mtmd)\.dll|LICENSE-LLVM-OpenMP)\z");
        public string Prepare(Model model,CancellationToken cancel) {
            var pack=Runtime(model);
            var folder=Path.Combine(root,"engine-"+Guid.NewGuid().ToString("N"));
            try {
                using(var input=File.OpenRead(Inputs(model).Archive(pack))) {
                    if(input.Length!=pack.size || Transfer.Digest(input,cancel)!=pack.Hash)
                        throw new InvalidDataException("Ошибка проверки llama.cpp. Повтори загрузку.");
                    input.Position=0;
                    Directory.CreateDirectory(folder);
                    using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
                        foreach(var entry in zip.Entries) {
                            if(!Allowed.IsMatch(entry.Name)) continue;
                            cancel.ThrowIfCancellationRequested();
                            using(var output=File.Open(Path.Combine(folder,entry.Name),FileMode.CreateNew,FileAccess.Write))
                            using(var origin=entry.Open()) origin.CopyTo(output);
                        }
                }
                if (!File.Exists(Path.Combine(folder,"llama-server.exe"))) throw new InvalidDataException();
                return folder;
            } catch {Discard(folder);throw;}
        }
        public void Discard(string folder) {
            try {
                if (folder==null || Path.GetDirectoryName(folder)!=root || !Regex.IsMatch(Path.GetFileName(folder),@"\Aengine-[a-f0-9]{32}\z")
                    || !Directory.Exists(folder) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) return;
                foreach(string file in Directory.GetFiles(folder))
                    if (Allowed.IsMatch(Path.GetFileName(file))) File.Delete(file);
                Directory.Delete(folder,false);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
}
