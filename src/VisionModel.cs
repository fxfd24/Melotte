using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Orbit {
    // Text-only chat never needs a projector. Eligible window tasks include
    // vision on their existing Start card, including a one-time transfer.
    enum WindowSight {Labels,Picture,Download}
    sealed class VisionModel {
        public string model {get;set;}
        public string repository {get;set;}
        public string revision {get;set;}
        public string license {get;set;}
        public string filename {get;set;}
        public long size {get;set;}
        public string digest {get;set;}
        internal static readonly VisionModel Spec=Embedded.Json<VisionModel>("Vision");
        internal const string Key="Qwen3.5-4B";
        internal bool For(Model m) {
            return m!=null && model==Key && m.key==Key && m.id==repository && m.sha==revision &&
                m.license==license && filename=="mmproj-F16.gguf" && size>0 && size<Hardware.GiB;
        }
        internal string Url {get{return "https://huggingface.co/"+repository+"/resolve/"+revision+"/"+filename;}}
    }

    sealed partial class ModelStore {
        // Only test targets may read an existing, pinned projector.
        readonly string fixture;
        internal ModelStore(Hardware machine,string folder,string fixtureFile):this(machine,folder) {
            fixture=fixtureFile;
        }
#if (VISION_PREVIEW && ATLEYRA_PREVIEW) || ATLEYRA_LAB
        readonly ModelStore existing;
        ModelStore(Hardware machine,ModelStore source,string file,string scratch):this(machine,scratch,file) {
            existing=source;
        }
#if ATLEYRA_LAB
        // No writes to the original profile. Only the pinned files are read.
        internal static ModelStore LabStore(Hardware machine,string projector=null) {
            var source=new ModelStore(machine,LabPaths.Weights);
            return new ModelStore(machine,source,projector,LabPaths.Scratch);
        }
#else
        internal static ModelStore PreviewWeights(Hardware machine) {
            string dir=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var source=new ModelStore(machine,Path.Combine(dir,"OrbitIsland","models"));
            string file=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..",".checks","vision",VisionModel.Spec.filename));
            var shared=new ModelStore(machine,source,file,null);
            return shared.CanShowWindow(VisionModel.Key)?shared:null;
        }
#endif
        ModelStore Inputs(Model model) {return existing!=null && VisionModel.Spec.For(model)?existing:this;}
#else
        ModelStore Inputs(Model model) {return this;}
#endif
        internal bool Borrowed(Model model) {return Inputs(model)!=this;}
        string Projector {get{return fixture??Path.Combine(root,VisionModel.Key,VisionModel.Spec.filename);}}
        internal bool VisionGPU(Model model) {
            return Machine.OnGPU(model) && Machine.VRam*.91>=model.Need+1.6;
        }
        internal bool FitsVision(Model model) {
            return VisionModel.Spec.For(model) && (VisionGPU(model) ||
                Machine.OnCPU(model) && Machine.Ram>=model.Need+5);
        }
        internal bool HasProjector {get{return Present(Projector,VisionModel.Spec.size);}}
        internal long ProjectorBytes {get{return Progress(Projector,VisionModel.Spec.size);}}
        internal WindowSight SightFor(string key,string goal) {
            if(key!=VisionModel.Key || !PictureRequest.Relevant(new TaskText(goal))) return WindowSight.Labels;
            var model=Model.Find(key);
            if(!FitsVision(model) || !Ready(model)) return WindowSight.Labels;
            if(HasProjector) return WindowSight.Picture;
            return HasVisionSpace((long)(Machine.FreeDisk*Hardware.GiB),VisionModel.Spec.size-ProjectorBytes)?
                WindowSight.Download:WindowSight.Labels;
        }
        internal static bool HasVisionSpace(long free,long pending) {
            return pending>=0 && free-pending>=2*Hardware.GiB;
        }
        void CheckVisionSpace(long remaining) {
            var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root)));
            if(!HasVisionSpace(drive.AvailableFreeSpace,remaining))
                throw new InvalidDataException("Загрузка зрения на паузе. Оставь на диске хотя бы 2 ГБ или выбери «Без снимка».");
        }
        internal bool CanShowWindow(string key) {
            if(key!=VisionModel.Key) return false;
            var model=Model.Find(key);
            return FitsVision(model) && Ready(model) && HasProjector;
        }
        internal string LockProjector(Model model,List<FileStream> locks,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            var spec=VisionModel.Spec;
            if(!FitsVision(model) || !HasProjector)
                throw new InvalidDataException("Проверь модуль зрения в разделе «Модели».");
            var file=File.OpenRead(Projector);
            locks.Add(file);
            if(file.Length!=spec.size || Transfer.Digest(file,cancel)!=spec.digest)
                throw new InvalidDataException("Модуль зрения не прошёл проверку. Удали модуль и загрузи его заново.");
            return Projector;
        }
        internal void InstallProjector(IProgress<string> progress,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            var model=Model.Find(VisionModel.Key);
            var spec=VisionModel.Spec;
            if(fixture!=null || !FitsVision(model) || !Ready(model))
                throw new InvalidDataException("Проверь модель Qwen 3.5 4B и доступную память.");
            CheckVisionSpace(spec.size-ProjectorBytes);
            Transfer.Download(spec.Url,Projector,spec.size,spec.digest,bytes=>{
                CheckVisionSpace(spec.size-bytes);
                progress.Report(bytes==spec.size?"Проверяю модуль зрения…":
                    "Зрение  ·  "+Hardware.Bytes(bytes)+" из "+Hardware.Bytes(spec.size)+"  ·  "+(100*bytes/spec.size)+"%");
            },cancel);
        }
        internal void DeleteProjector() {
            if(fixture!=null) throw new InvalidOperationException();
            if(File.Exists(Projector)) File.Delete(Projector);
            if(File.Exists(Projector+".part")) File.Delete(Projector+".part");
        }
    }
}
