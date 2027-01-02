using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Orbit {
    sealed class ModelFile {
        public string rfilename {get;set;}
        public long size {get;set;}
        public string digest {get;set;}
        public string Name { get {return Path.GetFileName(rfilename);} }
    }
    sealed class Model {
        public string key {get;set;}
        public string name {get;set;}
        public string id {get;set;}
        public string sha {get;set;}
        public string license {get;set;}
        public ModelFile[] files {get;set;}
        public long Size {get{return files.Sum(f=>f.size);}}
        public double Need {get{return Math.Ceiling((Size/Hardware.GiB*1.12+.85)*10)/10;}}
        public string Url(ModelFile file) {return "https://huggingface.co/"+id+"/resolve/"+sha+"/"+file.rfilename;}
        public static readonly Model[] All=Embedded.Json<Model[]>("Catalog");
        public static Model Find(string key) {
            return String.IsNullOrEmpty(key)?null:All.FirstOrDefault(m=>m.key==key);
        }
        public static bool Ollama(string key) {return key=="ollama:qwen3.5:4b";}
        public static bool PC(string key) {return Neural(key);}
        public static bool Neural(string key) {return Ollama(key) || Find(key)!=null;}
        public static string Display(string key) {
            var model=Find(key);
            return model!=null?model.name:Ollama(key)?"Ollama · Qwen 3.5 4B":"Выбрать модель";
        }
    }

    // Only dedicated graphics memory counts as VRAM. Shared memory uses the system RAM budget.
    sealed class Hardware {
        public const double GiB=1073741824d;
        public double Ram,FreeRam,VRam,FreeDisk;
        public string GPU;
        public bool Vulkan;
        public int Threads;
        public string Recommended;
        public static string Format(double value) {
            return Math.Max(0,value).ToString("0.#",CultureInfo.GetCultureInfo("ru-RU"))+" ГБ";
        }
        public static string Bytes(long bytes) {
            return bytes>=GiB?Format(bytes/GiB):Math.Ceiling(bytes/1048576d).ToString("0")+" МБ";
        }
        public bool OnGPU(Model model) {return Vulkan && VRam*.91>=model.Need;}
        public bool OnCPU(Model model) {return Ram-Math.Max(2.5,Ram*.16)>=model.Need;}
        public bool Fits(Model model) {return OnGPU(model) || OnCPU(model);}
        // The capacity check in the catalogue cannot predict how much memory
        // other programs will use by the time the process actually starts.
        internal static bool CanStartCPU(Model model,double available,double commit) {
            return available>=model.Need+.5 && commit>=model.Need+.5;
        }
        internal static void CheckCPU(Model model) {
            var mem=new MemoryStatus {Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            if(GlobalMemoryStatusEx(ref mem) && !CanStartCPU(model,mem.Available/GiB,mem.FreePage/GiB))
                throw new InvalidDataException("Для запуска на процессоре мало свободной памяти. Закрой лишние программы или выбери модель поменьше.");
        }
        internal static void CheckVisionMemory(Model model,bool gpu) {
            var mem=new MemoryStatus {Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            double need=gpu?2:model.Need+2.5;
            if(!GlobalMemoryStatusEx(ref mem) || mem.Available/GiB<need || mem.FreePage/GiB<need)
                throw new InvalidDataException("Для зрения мало свободной памяти. Закрой лишние программы или отключи показ окна.");
        }
        public string Fit(Model model) {
            if (OnGPU(model)) return "На видеокарте";
            if (!OnCPU(model)) return "Мало памяти";
            return FreeRam<model.Need+.5?"Освободи ОЗУ":"На процессоре";
        }
        public void Recommend() {
            // Prefer a small multilingual instruction model. New, experimental,
            // code-only or research-only entries must not displace a tested default.
            string[] keys={"Qwen3.5-9B","Qwen3.5-4B","Qwen3.5-2B","Qwen3-1.7B","Qwen3-0.6B"};
            var candidates=keys.Select(Model.Find).Where(m=>m!=null && (FreeDisk==0 || m.Size/GiB+.25<FreeDisk)).ToArray();
            var fast=candidates.FirstOrDefault(m=>OnGPU(m) && m.Need<=VRam*.8);
            var cpu=candidates.FirstOrDefault(m=>OnCPU(m) && m.Need<=Math.Min(FreeRam*.8,Threads>=12?4.7:2.2));
            var choice=fast??cpu??candidates.LastOrDefault(m=>OnCPU(m) && FreeRam>=m.Need+.25);
            Recommended=choice==null?"":choice.key;
        }
        public void RefreshMemory() {
            var mem=new MemoryStatus {Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            if(GlobalMemoryStatusEx(ref mem)) {
                Ram=mem.Total/GiB;FreeRam=mem.Available/GiB;
            }
            try {FreeDisk=new DriveInfo(Path.GetPathRoot(Preferences.PathName)).AvailableFreeSpace/GiB;}
            catch(Exception) {}
            Recommend();
        }
        public static Hardware Detect() {
            var h=new Hardware {GPU="Встроенная графика",Threads=Environment.ProcessorCount};
            h.RefreshMemory();
            try {
                h.ReadAdapters();
                h.Vulkan=File.Exists(Path.Combine(Environment.SystemDirectory,"vulkan-1.dll"));
            } catch (Exception) {h.Vulkan=false;}
            h.Recommend();
            return h;
        }
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus {
            public uint Length,Load;
            public ulong Total,Available,TotalPage,FreePage,TotalVirtual,FreeVirtual,Extended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus mem);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Adapter {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
            public uint Vendor,Device,SubSys,Revision;
            public UIntPtr Dedicated,System,Shared;
            public uint Low,High,Flags;
        }
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid guid,out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enumerate(IntPtr factory,uint i,out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr adapter,out Adapter desc);
        static Delegate Method(IntPtr obj,int slot,Type type) {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),type);
        }
        void ReadAdapters() {
            Guid guid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory;
            if (CreateDXGIFactory1(ref guid,out factory)<0) return;
            try {
                var enumerate=(Enumerate)Method(factory,12,typeof(Enumerate)); // IDXGIFactory1::EnumAdapters1
                double best=-1;
                for(uint index=0;index<32;index++) {
                    IntPtr adapter;
                    if(enumerate(factory,index,out adapter)<0) break;
                    try {
                        var describe=(Describe)Method(adapter,10,typeof(Describe)); // IDXGIAdapter1::GetDesc1
                        Adapter info;
                        if(describe(adapter,out info)<0 || (info.Flags&3)!=0) continue;
                        double amount=info.Dedicated.ToUInt64()/GiB;
                        if (amount<=best || String.IsNullOrEmpty(info.Name)) continue;
                        best=amount;
                        GPU=info.Name.Trim();
                        VRam=amount<.75?0:amount;
                    } finally {Marshal.Release(adapter);}
                }
            } finally {Marshal.Release(factory);}
        }
    }
}
