using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    partial class Island {
        CancellationTokenSource modelDownload;
        Model loadingModel;
        string modelStatus;
        string DownloadTerms(Model model) {
            return "Скачать "+model.name+" и движок llama.cpp на этот ПК? Осталось "+Hardware.Bytes(Models.Missing(model))+
                ".\n\nИсточник весов   ·   "+model.id+"\nЛицензия модели   ·   "+model.license+
                "\n\nПроверь условия на странице модели, особенно для работы или публикаций. После загрузки Atleyra проверит SHA-256 каждого файла.";
        }
        void BeginChatDownload(Model model,string prompt,bool forTask=false) {
            if(modelDownload!=null) {AssistantStatus("Загрузка уже идёт. Открой каталог, чтобы приостановить её.");return;}
            Say(DownloadTerms(model)+(forTask?" Загрузка не даёт доступа к окнам.":prompt.Length>0?" Если чат останется открытым, вернусь к твоему вопросу.":""),
                Pick("Скачать и выбрать",delegate {
                    if(checking || modelDownload!=null || Lite || !Models.Space(model) || !Models.Machine.Fits(model)) {
                        AssistantStatus("Проверь режим работы, доступную память и место на диске.");return;
                    }
                    GetModel(model,prompt,forTask);
                },proposedDraft:forTask?prompt:null),ResourceButton("Условия и источник модели","https://huggingface.co/"+model.id+"/tree/"+model.sha),
                forTask?Pick("Не сейчас",delegate {AssistantStatus("Загрузка отменена.");}):SectionButton("Другие модели",Section.Models));
        }
        async void GetModel(Model model,string question=null,bool forTask=false) {
            if(checking || modelDownload!=null || Lite) return;
            var store=Models;
            var cts=modelDownload=new CancellationTokenSource();
            loadingModel=model;
            bool installed=false;
            modelStatus="Готовлю загрузку…";
            if(center!=null) center.RefreshModels();
            var owner=ChatBook.Current;
            string originalBrain=BrainKey;
            if(question!=null) {
                Say("Скачиваю "+model.name+". Можно свернуть чат. Если прервёшь загрузку, продолжишь позже с того же места.",
                    Pick("Пауза",delegate{if(modelDownload==cts) cts.Cancel();},true),SectionButton("Каталог",Section.Models));
            }
            int request=turn;
            var progress=new Progress<string>(text=>{
                if(modelDownload!=cts) return;
                modelStatus=text;
                if(center!=null) center.ModelProgress(text);
                if(question!=null && request==turn && !historyOpen && !speech.Busy && !touring && ai==null)
                    AssistantStatus("Загрузка   ·   "+text);
            });
            try {
                await Task.Run(delegate {store.Install(model,progress,cts.Token);},cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                installed=true;
                modelStatus=model.name+" готова. Нажми «Выбрать».";
            } catch(OperationCanceledException) {modelStatus="Загрузка на паузе. Её можно продолжить.";}
            catch(InvalidDataException ex){modelStatus=ex.Message;}
            catch(Exception){modelStatus=cts.IsCancellationRequested?"Загрузка на паузе. Её можно продолжить.":"Не удалось скачать модель. Проверь интернет и свободное место.";}
            finally {modelDownload=null;loadingModel=null;cts.Dispose();}
            bool same=request==turn && owner==ChatBook.Current && !Lite && chatGeneration==null && ai==null && !speech.Busy && !historyOpen;
            if(forTask) same=same && originalBrain==BrainKey && !actionMode && !touring &&
                (phraseBox.Text.Length==0 || phraseBox.Text.Trim()==question);
            if(question!=null && same) {
                if(installed && forTask) {
                    SelectBrain(model.key,true);
                    modelStatus="Выбрана "+model.name;
                    Say("Модель готова. Перенести задачу в «Действия» для проверки?",
                        Pick("Подготовить задачу",delegate {PrepareTask(question);},proposedDraft:question),
                        Pick("Не сейчас",delegate {AssistantStatus("Задача не запущена.");}));
                } else if(installed) {
                    SelectBrain(model.key,true);
                    modelStatus="Выбрана "+model.name;
                    if(question.Length>0 && expanded && page==Page.Agent && commandPage.IsVisible) Reply(question);
                    else Say("Готово. Для общения выбрана "+model.name+".",question.Length==0?new Choice[0]:
                        new[]{Pick("Ответить на мой вопрос",delegate{Reply(question);})});
                } else Say(modelStatus,ChatModelButton(model,question,forTask),SectionButton("Каталог",Section.Models));
            }
            if(center!=null) center.RefreshModels();
            if(installed && (center==null || !center.IsVisible) && (!expanded || page!=Page.Agent || !same))
                Balloon("Модель загружена",modelStatus);
        }

        sealed partial class Center {
            ScrollViewer skillsList;
            TextBlock status;
            bool probing;
            string query="";
            int modelPage,filter;
            Canvas rows,filters;
            TextBox queryBox;
            internal void ModelProgress(string text) {
                if(!gone && active==Section.Models && status!=null) status.Text=text;
            }
            internal void RefreshModels() {
                if(active==Section.Models && !gone) Page(Section.Models,false);
            }
            void Pick(string key) {
                host.SelectBrain(key);
                host.modelStatus="Выбрано   ·   "+Model.Display(key);
                RefreshModels();
                if(host.center==this && host.InSettings) {
                    if(trail.Count==0 && host.settingsOrigin==Orbit.Page.Agent && !host.returnCompact) {
                        host.SettingsChat();host.AssistantStatus(host.modelStatus);
                    } else Header();
                }
            }
            async void Connect() {
                if(probing) return;
                probing=true;ModelProgress("Проверяю локальную Ollama…");
                bool ok=false;
                try {ok=await LocalBrain.OllamaReady(CancellationToken.None);} catch(Exception) {}
                probing=false;
                if(gone || active!=Section.Models || !IsVisible) return;
                if(ok && !host.Lite) Pick("ollama:qwen3.5:4b");
                else ModelProgress("Не нашёл qwen3.5:4b в локальной Ollama на порту 11434.");
            }
            void CompactMode(string title,string subtitle,string key,int x) {
                bool on=host.BrainKey==key;
                var cell=UI.Box(null,0,0,315,66);cell.IsHitTestVisible=false;
                UI.Text(cell,title,15,9,260,16,on?cyan:UI.White,true);
                UI.Text(cell,subtitle,15,34,286,13,UI.Grey);
                if(on) UI.Put(cell,UI.Icon("check",18,cyan),280,13);
                var b=UI.Button(body,x,40,315,66,cell,title,delegate{Pick(key);},on?UI.Tone("#163039","#CCF2EC"):card,16);
                b.ToolTip=key=="mini"?"Управление только островком":"Базовые команды ПК без загрузки большой модели";
            }
            void ModelPage() {
                Heading("Модели","Чат работает на этом компьютере. Доступ к окнам включается отдельно в «Действиях».");
                CompactMode("Aylbi Mini","Встроена  ·  команды островка","mini",0);
                CompactMode("Команды Windows","Одно действие  ·  без загрузки","rules",325);
                if(host.Lite) {
                    var note=Card(body,136,188);
                    UI.Put(note,UI.Icon("bolt",26,green),20,22);
                    UI.Text(note,"Включён режим Lite",58,20,525,19,UI.White,true);
                    Paragraph(note,21,59,592,72,"Доступны Aylbi Mini и отдельные команды Windows. Для беседы и задач в несколько шагов нужен обычный режим.",15);
                    Btn(note,20,134,205,"Режим работы",delegate{Page(Section.Performance);},true);
                    return;
                }
                var hw=host.Models.Machine;
                if(!host.checking) hw.RefreshMemory();
                UI.Text(body,"Локальные модели",3,122,222,19,UI.White,true);
                var gpu=hw.VRam>0?hw.GPU.Replace("NVIDIA GeForce ","").Replace(" Laptop GPU","")+" · "+Hardware.Format(hw.VRam):"Процессор";
                UI.Text(body,gpu+"   /   "+Hardware.Format(hw.Ram)+" ОЗУ",221,126,414,13.3,UI.Grey,false,TextAlignment.Right);
                var field=UI.Panel(body,0,161,219,37,12,bg);
                field.BorderBrush=Artwork.Ink("#5C697E");field.BorderThickness=new Thickness(1);
                var icon=UI.Put(body,UI.Icon("search",16,UI.Grey),9,171);
                icon.IsHitTestVisible=false;
                queryBox=new TextBox {Text=query,Width=164,Height=33,MaxLength=88,Foreground=UI.White,CaretBrush=cyan,BorderThickness=new Thickness(0),
                    Background=UI.Clear,VerticalContentAlignment=VerticalAlignment.Center,FontSize=14};
                UI.Put(body,queryBox,28,163);UI.Name(queryBox,"Искать по имени, размеру или лицензии");
                var hint=UI.Text(body,"Найти модель",31,169,152,14,UI.Grey);
                var clear=UI.Symbol(body,187,165,28,"close","Очистить поиск",delegate{queryBox.Clear();queryBox.Focus();},UI.Grey,null,15);
                UI.Show(hint,query=="");UI.Show(clear,query!="");
                queryBox.GotKeyboardFocus+=delegate{field.BorderBrush=cyan;};
                queryBox.LostKeyboardFocus+=delegate{field.BorderBrush=Artwork.Ink("#5C697E");};
                queryBox.TextChanged+=delegate {
                    query=queryBox.Text;modelPage=0;UI.Show(hint,query=="");UI.Show(clear,query!="");RenderCatalog();
                };
                filters=UI.Box(body,228,161,412,37);
                rows=UI.Box(body,0,209,640,302);
                rows.PreviewMouseWheel+=delegate(object o,System.Windows.Input.MouseWheelEventArgs e) {
                    modelPage+=e.Delta<0?1:-1;RenderCatalog();e.Handled=true;
                };
                RenderCatalog();
                if(host.loadingModel!=null) {
                    status=UI.Text(body,host.modelStatus,5,525,470,14,cyan,true);
                    Btn(body,485,514,155,"Пауза",delegate{if(host.modelDownload!=null) host.modelDownload.Cancel();},false,amber);
                } else {
                    string detail=host.modelStatus??("Свободно "+Hardware.Format(hw.FreeDisk)+" на диске. Нажми на название модели, чтобы открыть источник и условия.");
                    status=Paragraph(body,5,516,465,52,detail,13.6,host.modelStatus==null?UI.Grey:cyan);
                    var b=Btn(body,475,515,165,Model.Ollama(host.BrainKey)?"Ollama выбрана":"Своя Ollama",Connect,false,UI.Grey);
                    b.ToolTip="Подключить локальную модель qwen3.5:4b в Ollama";
                }
            }

            internal static string LicenseLabel(string license) {
                switch(license) {
                    case "apache-2.0":return "Apache 2.0";
                    case "mit":return "MIT";
                    case "gemma":return "Gemma";
                    case "qwen-research":return "Qwen Research";
                    case "falcon-llm-license":return "Falcon LLM";
                    case "nvidia-nemotron-open-model-license":return "NVIDIA Nemotron";
                    case "nvidia-open-model-license":return "NVIDIA Open";
                    case "deepseek-license":return "DeepSeek";
                    case "lfm1.0":return "LFM 1.0";
                    case "qwen":return "Qwen";
                    default:return license.StartsWith("llama3")?"Llama "+license.Substring(5):license;
                }
            }
            static string SearchText(string value) {
                return new string(value.ToLowerInvariant().Where(Char.IsLetterOrDigit).ToArray());
            }
            internal static Model[] FilterModels(ModelStore store,string key,string text,int choice) {
                string needle=SearchText(text);
                var hw=store.Machine;
                return Model.All.Where(m=>
                    (choice==0 || choice==1 && hw.Fits(m) && (store.Ready(m) || store.Space(m)) ||
                    choice==2 && (store.Ready(m) || store.Downloaded(m)>0) ||
                    choice==3 && m.key.IndexOf("code",StringComparison.OrdinalIgnoreCase)>=0) &&
                    (needle=="" || SearchText(m.name+" "+m.key+" "+m.id+" "+m.license+" "+Hardware.Bytes(m.Size)).Contains(needle)))
                    .OrderByDescending(m=>m.key==key).ThenByDescending(m=>m.key==hw.Recommended)
                    .ThenBy(m=>m.Size).ToArray();
            }
            void RenderCatalog() {
                var store=host.Models;
                var hw=store.Machine;
                filters.Children.Clear();rows.Children.Clear();
                string[] titles={"Все "+Model.All.Length,"Подходят","На диске","Для кода"};
                int[] x={0,93,207,310,413};
                for(int i=0;i<titles.Length;i++) {
                    int n=i;
                    var option=UI.Button(filters,x[i],0,x[i+1]-x[i]-5,37,titles[i],titles[i],delegate {
                        filter=n;modelPage=0;RenderCatalog();
                    },filter==n?UI.Tone("#223D45","#CCE1F6"):card,12);
                    option.Foreground=filter==n?cyan:UI.Grey;
                }
                var matches=FilterModels(store,host.BrainKey,query,filter);
                const int perPage=4;
                int pages=Math.Max(1,(matches.Length+perPage-1)/perPage);
                modelPage=Math.Max(0,Math.Min(modelPage,pages-1));
                if(matches.Length==0) {
                    Paragraph(rows,17,88,594,66,filter==2 && query==""?"На этом ПК пока нет скачанных моделей. Загляни в «Подходят».":"По этому запросу нет моделей. Измени фильтр или попробуй другое название.",15);
                    Btn(rows,17,160,169,"Показать все",delegate {queryBox.Text="";filter=0;modelPage=0;RenderCatalog();});
                }
                int top=0;
                foreach(var m in matches.Skip(modelPage*perPage).Take(perPage)) {
                    var model=m;
                    bool on=host.BrainKey==model.key,recommended=hw.Recommended==model.key,ready=store.Ready(model);
                    bool partial=store.Downloaded(model)>0,fits=hw.Fits(model),space=store.Space(model);
                    bool busy=host.loadingModel==model;
                    var row=UI.Box(rows,0,top,640,61);top+=66;
                    var panel=UI.Panel(row,0,0,640,61,15,on?UI.Tone("#153036","#D6E8F4"):card);
                    if(recommended && !on) {panel.BorderBrush=UI.Tone("#367C63","#2F805C");panel.BorderThickness=new Thickness(1.3);}
                    var color=!fits?UI.Grey:hw.OnGPU(model)?green:amber;
                    UI.Text(row,model.name,14,7,268,15.2,UI.White,true);
                    UI.Text(row,(ready?"На диске  ·  ":"")+Hardware.Bytes(model.Size)+"   /   "+LicenseLabel(model.license),14,33,276,12.8,UI.Grey);
                    UI.Text(row,!ready && !space?"Мало места":hw.Fit(model),292,8,168,13.8,!space && !ready?amber:color,true);
                    UI.Text(row,(recommended?"Мой выбор · ":"Память ≈ ")+Hardware.Format(model.Need),292,33,168,12.7,recommended?green:UI.Grey);
                    var info=UI.Button(row,0,0,283,61,"",model.name+" · "+model.license+" · источник и условия на Hugging Face",
                        delegate{Link("https://huggingface.co/"+model.id+"/tree/"+model.sha);});
                    info.ToolTip=model.id+"   ↗\n"+model.license+"   ·   "+Hardware.Bytes(model.Size);
                    string label=busy?"Пауза":on && ready?"Выбрана":ready?"Выбрать":partial?"Продолжить":"Скачать";
                    var button=Btn(row,465,12,126,label,delegate {
                        if(busy) {if(host.modelDownload!=null) host.modelDownload.Cancel();return;}
                        if(ready){Pick(model.key);return;}
                        if(!Confirm(host.DownloadTerms(model),"Скачать модель?")) return;
                        host.GetModel(model);
                    },(recommended || ready) && !on && !busy,busy?amber:on?green:null);
                    UI.Name(button,label+" · "+model.name);
                    button.IsEnabled=busy || fits && (ready?!on:space && host.modelDownload==null);
                    if((partial || ready) && !busy) UI.Symbol(row,598,14,32,"close","Удалить файлы "+model.name,delegate {
                        if(!Confirm("Удалить "+model.name+" с этого компьютера? Если она выбрана, включится Aylbi Mini.","Удалить модель?"))return;
                        if(on) host.SelectBrain("mini");
                        try {store.Delete(model);host.modelStatus="Файлы модели удалены.";}
                        catch(Exception){host.modelStatus="Файлы заняты. Заверши запрос и попробуй снова.";}
                        RefreshModels();
                    },UI.Grey);
                }
                UI.Text(rows,"Моделей "+matches.Length+"   ·   Память оценена для контекста 4K",4,273,418,13,UI.Grey);
                var back=Btn(rows,430,266,67,"Назад",delegate{modelPage--;RenderCatalog();},false,null,34);
                back.IsEnabled=modelPage>0;
                UI.Text(rows,(modelPage+1)+" / "+pages,500,272,67,13,UI.White,true,TextAlignment.Center);
                Btn(rows,571,266,69,"Далее",delegate{modelPage++;RenderCatalog();},false,null,34).IsEnabled=modelPage+1<pages;
            }
        }
    }
}
