using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace Orbit {
    // One explicit microphone request at a time. No capture is made until the
    // recognizer is ready and the UI has been notified of the recording state.
    internal sealed class VoiceInput : IDisposable {
        const int SampleRate=16000, MaxSeconds=12;
        readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
        readonly string dllFolder,modelFolder;
        readonly object sessionLock=new object();
        bool disposed;
        Session current;

        sealed class Session {
            public readonly ManualResetEventSlim Stop=new ManualResetEventSlim();
            public volatile bool Cancelled;
            public bool Stopping;
        }

        public VoiceInput(string dllFolder,string modelFolder) {
            this.dllFolder=dllFolder;
            this.modelFolder=modelFolder;
        }
        public bool Busy {get{return current!=null;}}
        public bool Recording {get;private set;}
        public event Action<string> Result,Error,Status;

        public void Start() {
            if (disposed || Busy) return;
            Session session=current=new Session();
            Task.Run(delegate {Run(session);});
            Report(Status,"Подготовка…");
        }
        public void Stop() {
            if (!Busy || current.Stopping) return;
            if (!Recording) {Cancel();return;}
            current.Stop.Set();
            Recognizing(current);
        }
        public void Cancel() {
            if (!Busy) return;
            current.Cancelled=true;
            current.Stop.Set();
            Recording=false;
            current=null;
        }
        public void Dispose() {
            disposed=true;
            Cancel();
        }
        static void Report(Action<string> handler,string message) {
            if (handler!=null) handler(message);
        }
        void Recognizing(Session session) {
            if (current!=session || session.Stopping) return;
            session.Stopping=true;
            Recording=false;
            Report(Status,"Распознаю…");
        }

        void Run(Session session) {
            string message=null,problem=null;
            try {
                // A cancelled load can still be returning from native code when
                // the next request arrives. Never share a model between workers.
                lock (sessionLock) {
                    if (session.Cancelled) return;
                    if (String.IsNullOrWhiteSpace(dllFolder) || String.IsNullOrWhiteSpace(modelFolder) ||
                        !File.Exists(Path.Combine(dllFolder,"libvosk.dll")) || !Directory.Exists(modelFolder))
                        throw new VoiceError("Нужен голосовой пакет");
                    using (var engine=new Vosk()) {
                        engine.Open(dllFolder,modelFolder);
                        if (session.Cancelled) return;
                        ui.Invoke(new Action(delegate {
                            if (current!=session) return;
                            Recording=true;
                            Report(Status,"Говори…");
                        }));
                        if (session.Cancelled) return;
                        byte[] audio=new byte[MaxSeconds*SampleRate*2];
                        try {
                            int length=session.Stop.IsSet?0:Capture(session,audio);
                            if (session.Cancelled) return;
                            ui.BeginInvoke(new Action(delegate {Recognizing(session);}));
                            if (length>0) message=engine.Decode(audio,length,session);
                            if (String.IsNullOrWhiteSpace(message)) problem="Не расслышал. Попробуй ещё раз";
                        } finally {
                            Array.Clear(audio,0,audio.Length);
                        }
                    }
                }
            } catch (VoiceError e) {problem=e.Message;}
            catch (Exception) {problem="Не удалось распознать речь";}
            finally {
                ui.BeginInvoke(new Action(delegate {
                    session.Stop.Dispose();
                    if (current!=session) return;
                    Recording=false;
                    current=null;
                    if (problem!=null) Report(Error,problem);
                    else if (message!=null) Report(Result,message);
                }));
            }
        }

        sealed class VoiceError : Exception {
            public VoiceError(string message):base(message) {}
        }

        // One 12-second PCM buffer. waveInReset returns even a partially filled
        // header on Stop, without audio callbacks or temporary files.
        static int Capture(Session session,byte[] audio) {
            var format=new WaveFormat {Tag=1,Channels=1,Rate=SampleRate,BytesPerSecond=SampleRate*2,
                BlockAlign=2,BitsPerSample=16};
            IntPtr device;
            uint result=waveInOpen(out device,UInt32.MaxValue,ref format,IntPtr.Zero,IntPtr.Zero,0);
            if (result==4 || result==12) throw new VoiceError("Микрофон занят");
            if (result==2 || result==6) throw new VoiceError("Микрофон не найден");
            if (result!=0) throw new VoiceError("Проверь доступ к микрофону");
            var header=new WaveHeader[1];
            var dataPin=new GCHandle();
            var headerPin=new GCHandle();
            bool prepared=false,queued=false;
            uint size=(uint)Marshal.SizeOf(typeof(WaveHeader));
            try {
                dataPin=GCHandle.Alloc(audio,GCHandleType.Pinned);
                header[0].Data=dataPin.AddrOfPinnedObject();
                header[0].Size=(uint)audio.Length;
                headerPin=GCHandle.Alloc(header,GCHandleType.Pinned);
                IntPtr pointer=headerPin.AddrOfPinnedObject();
                if (waveInPrepareHeader(device,pointer,size)!=0) throw new VoiceError("Микрофон недоступен");
                prepared=true;
                if (session.Stop.IsSet) return 0;
                queued=waveInAddBuffer(device,pointer,size)==0;
                if (!queued || waveInStart(device)!=0)
                    throw new VoiceError("Проверь доступ к микрофону");
                session.Stop.Wait(TimeSpan.FromSeconds(MaxSeconds));
                if (waveInReset(device)!=0) throw new VoiceError("Микрофон отключён");
                queued=false;
                return (int)Math.Min(header[0].Recorded,(uint)audio.Length)&~1;
            } finally {
                if (queued) waveInReset(device);
                if (prepared) waveInUnprepareHeader(device,headerPin.AddrOfPinnedObject(),size);
                waveInClose(device);
                if (headerPin.IsAllocated) headerPin.Free();
                if (dataPin.IsAllocated) dataPin.Free();
            }
        }

        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct WaveFormat {
            public ushort Tag,Channels;
            public uint Rate,BytesPerSecond;
            public ushort BlockAlign,BitsPerSample,ExtraSize;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WaveHeader {
            public IntPtr Data;
            public uint Size,Recorded;
            public IntPtr User;
            public uint Flags,Loops;
            public IntPtr Next,Reserved;
        }
        [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr device,uint id,ref WaveFormat format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr device,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr device,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr device);
        [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr device);
        [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr device,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr device);

        sealed class Vosk : IDisposable {
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr ModelNew(byte[] path);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr RecognizerNew(IntPtr model,float rate);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Accept(IntPtr recognizer,IntPtr buffer,int bytes);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Text(IntPtr recognizer);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Release(IntPtr handle);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void LogLevel(int level);
            [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
            static extern IntPtr LoadLibraryExW(string file,IntPtr reserved,uint flags);
            [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
            static extern IntPtr GetProcAddress(IntPtr library,string function);
            [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr library);
            const uint SearchDllDirectory=0x100,SearchSystem32=0x800;
            IntPtr library,model,recognizer;
            Release freeRecognizer,freeModel;
            Accept accept;
            Text result,final;

            T Bind<T>(string name) where T:class {
                IntPtr proc=GetProcAddress(library,"vosk_"+name);
                if (proc==IntPtr.Zero) throw new VoiceError("Несовместимый голосовой пакет");
                return (T)(object)Marshal.GetDelegateForFunctionPointer(proc,typeof(T));
            }
            public void Open(string folder,string modelPath) {
                string path=Path.GetFullPath(Path.Combine(folder,"libvosk.dll"));
                try {VoicePack.VerifyLibraries(Path.GetDirectoryName(path));}
                catch (InvalidDataException) {throw new VoiceError("Переустанови голосовой пакет");}
                catch (IOException) {throw new VoiceError("Проверь файлы голосового пакета");}
                catch (UnauthorizedAccessException) {throw new VoiceError("Нет доступа к голосовому пакету");}
                library=LoadLibraryExW(path,IntPtr.Zero,SearchDllDirectory|SearchSystem32);
                if (library==IntPtr.Zero) throw new VoiceError("Не удалось загрузить Vosk");
                Bind<LogLevel>("set_log_level")(-1);
                freeRecognizer=Bind<Release>("recognizer_free");
                freeModel=Bind<Release>("model_free");
                accept=Bind<Accept>("recognizer_accept_waveform");
                result=Bind<Text>("recognizer_result");
                final=Bind<Text>("recognizer_final_result");
                var create=Bind<ModelNew>("model_new");
                string directory=Path.GetFullPath(modelPath)+"\0";
                model=create(Encoding.UTF8.GetBytes(directory));
                // Older Windows builds may ignore the UTF-8 manifest. The
                // Windows Vosk C runtime then expects the system code page.
                if (model==IntPtr.Zero && Encoding.Default.CodePage!=65001 && Encoding.UTF8.GetByteCount(directory)>directory.Length) {
                    var local=Encoding.Default.GetBytes(directory);
                    if (Encoding.Default.GetString(local)==directory) model=create(local);
                }
                if (model==IntPtr.Zero) throw new VoiceError("Проверь файлы модели речи");
                recognizer=Bind<RecognizerNew>("recognizer_new")(model,SampleRate);
                if (recognizer==IntPtr.Zero) throw new VoiceError("Ошибка запуска Vosk");
            }
            public string Decode(byte[] audio,int length,Session session) {
                var words=new List<string>();
                var pinned=GCHandle.Alloc(audio,GCHandleType.Pinned);
                try {
                    const int chunk=6400;
                    for (int i=0;i<length;i+=chunk) {
                        if (session.Cancelled) return null;
                        int endpoint=accept(recognizer,IntPtr.Add(pinned.AddrOfPinnedObject(),i),Math.Min(chunk,length-i));
                        if (endpoint<0) throw new VoiceError("Ошибка распознавания");
                        if (endpoint>0) Append(words,result(recognizer));
                    }
                    if (!session.Cancelled) Append(words,final(recognizer));
                    return String.Join(" ",words);
                } finally {pinned.Free();}
            }
            static void Append(List<string> words,IntPtr pointer) {
                if (pointer==IntPtr.Zero) return;
                int size=0;
                while (Marshal.ReadByte(pointer,size)!=0) size++;
                var bytes=new byte[size];
                Marshal.Copy(pointer,bytes,0,size);
                var item=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
                object text;
                if (item!=null && item.TryGetValue("text",out text) && !String.IsNullOrWhiteSpace(text as string))
                    words.Add(((string)text).Trim());
            }
            public void Dispose() {
                if (recognizer!=IntPtr.Zero) freeRecognizer(recognizer);
                if (model!=IntPtr.Zero) freeModel(model);
                if (library!=IntPtr.Zero) FreeLibrary(library);
            }
        }
    }
}
