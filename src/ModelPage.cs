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
        async void GetModel(Model model) {
            if(checking || modelDownload!=null) return;
            var store=Models;
            var cts=modelDownload=new CancellationTokenSource();
            loadingModel=model;
            modelStatus="Готовлю загрузку…";
            if(center!=null) center.RefreshModels();
            var progress=new Progress<string>(text=>{
                if(modelDownload!=cts) return;
                modelStatus=text;
                if(center!=null) center.ModelProgress(text);
            });
            try {
                await Task.Run(delegate {store.Install(model,progress,cts.Token);},cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                modelStatus=model.name+" готова. Нажми «Выбрать».";
                if(center==null || !center.IsVisible) Balloon("Модель загружена",modelStatus);
            } catch(OperationCanceledException) {modelStatus="Загрузка на паузе. Её можно продолжить.";}
            catch(InvalidDataException ex){modelStatus=ex.Message;}
            catch(Exception){modelStatus=cts.IsCancellationRequested?"Загрузка на паузе. Её можно продолжить.":"Не удалось скачать модель. Проверь интернет и свободное место.";}
            finally {
                modelDownload=null;loadingModel=null;cts.Dispose();
                if(center!=null) center.RefreshModels();
            }
        }
        sealed partial class Center {
            ScrollViewer modelsList,skillsList;
            TextBlock status;
            bool probing;
            internal void ModelProgress(string text) {
                if(!gone && active==Section.Models && status!=null) status.Text=text;
            }
            internal void RefreshModels() {
                if(active!=Section.Models || gone) return;
                double y=modelsList==null?0:modelsList.VerticalOffset;
                Page(Section.Models,false);
                if(modelsList!=null) modelsList.ScrollToVerticalOffset(y);
            }
            void Pick(string key) {
                if(Model.Neural(key) && !Model.Neural(host.BrainKey) && !Confirm(
                    "Орби сможет читать видимые элементы выбранного окна и управлять программами. Задачи выполняются локально. Проверяй нажатия и отправку данных. Кнопка «Стоп» прервёт работу.",
                    "Открыть Вселенную?")) return;
                if(key=="rules" && !Model.PC(host.BrainKey) && !Confirm("Разрешить открывать программы и управлять окнами после подтверждения?","Команды Windows")) return;
                host.SelectBrain(key);
                host.modelStatus="Выбрано   ·   "+Model.Display(key);
                RefreshModels();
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
                var b=UI.Button(body,x,40,315,66,cell,title,delegate{Pick(key);},on?Artwork.Ink("#163039"):card,16);
                b.ToolTip=key=="mini"?"Управление только островком":"Базовые команды ПК без загрузки большой модели";
            }
            void ModelPage() {
                modelsList=null;
                Heading("Модели","Выбери, чем управляет помощник. Для простых команд интернет не нужен.");
                CompactMode("Orbit Mini","Только островок   ·   встроена","mini",0);
                CompactMode("Команды Windows","Одно действие   ·   без загрузки","rules",325);
                if(host.Lite) {
                    var note=Card(body,136,188);
                    UI.Put(note,UI.Icon("bolt",26,green),20,22);
                    UI.Text(note,"Включён режим Lite",58,20,525,19,UI.White,true);
                    Paragraph(note,21,59,592,72,"Орби использует встроенную Mini и умеет выполнять отдельные команды Windows. Для задач в несколько шагов и каталога больших моделей нужен обычный режим.",15);
                    Btn(note,20,134,205,"Режим работы",delegate{Page(Section.Performance);},true);
                    Btn(note,236,134,216,"Перейти к таблицам",delegate{Page(Section.Tables);},false,green);
                    return;
                }
                var store=host.Models;
                var hw=store.Machine;
                UI.Text(body,"Вселенная   ·   агенты для ПК",3,123,340,19,UI.White,true);
                UI.Text(body,Hardware.Format(hw.FreeDisk)+" свободно",357,128,280,14,UI.Grey,false,TextAlignment.Right);
                var gpu=hw.VRam>0?hw.GPU.Replace("NVIDIA GeForce ","").Replace(" Laptop GPU","")+"  ·  "+Hardware.Format(hw.VRam):"Без выделенной видеопамяти";
                UI.Text(body,gpu+(hw.VRam>0?" VRAM":"")+"   /   "+Hardware.Format(hw.Ram)+" ОЗУ   /   "+hw.Threads+" потоков",4,156,635,14,UI.Grey);
                UI.Text(body,"Для задач в несколько шагов начни с 4B. Маленькие модели чаще ошибаются.",4,179,635,13,UI.Dim);
                var stack=new StackPanel();
                foreach(var m in Model.All.OrderByDescending(m=>m.key==host.BrainKey).ThenByDescending(m=>m.key==hw.Recommended)) {
                    var model=m;
                    bool on=host.BrainKey==model.key, recommended=hw.Recommended==model.key,ready=store.Ready(model);
                    bool partial=store.Downloaded(model)>0, fits=hw.Fits(model), space=store.Space(model);
                    bool busy=host.loadingModel==model;
                    var row=UI.Box(null,0,0,640,77);stack.Children.Add(row);
                    var panel=UI.Panel(row,0,0,640,71,15,on?Artwork.Ink("#153036"):card);
                    if(recommended && !on) {panel.BorderBrush=Artwork.Ink("#37645C");panel.BorderThickness=new Thickness(1);}
                    var color=!fits?UI.Grey:hw.OnGPU(model)?green:amber;
                    UI.Text(row,model.name,14,10,291,16,UI.White,true);
                    UI.Text(row,(ready?"На диске  ·  ":"")+Hardware.Bytes(model.Size)+"   /   ≈ "+Hardware.Format(model.Need)+" памяти",14,37,295,13,UI.Grey);
                    UI.Text(row,hw.Fit(model),310,11,166,14,color,true);
                    UI.Text(row,recommended?"Рекомендую":(!ready && !space)?"Мало места":(model.license=="mit"?"MIT":"Apache 2.0"),310,36,165,13,recommended?green:UI.Grey);
                    var info=UI.Button(row,0,0,300,71,"","Открыть описание, источник и лицензию на Hugging Face",delegate{Link("https://huggingface.co/"+model.id);});
                    UI.Name(info,model.name+"   ·   О модели и лицензии");
                    string label=busy?"Пауза":on && ready?"Выбрана":ready?"Выбрать":partial?"Продолжить":"Скачать";
                    var button=Btn(row,477,17,115,label,delegate {
                        if(busy) {if(host.modelDownload!=null) host.modelDownload.Cancel();return;}
                        if(ready){Pick(model.key);return;}
                        if(!Confirm("Модель "+model.name+" и движок llama.cpp будут храниться на этом компьютере. Осталось скачать "+Hardware.Bytes(store.Missing(model))+
                            ".\n\nИсточник весов   ·   "+model.id+"\nЛицензия   ·   "+model.license+
                            "\n\nOrbit проверит контрольную сумму каждого файла.","Скачать модель?")) return;
                        host.GetModel(model);
                    },(recommended || ready) && !on && !busy,busy?amber:on?green:null);
                    button.IsEnabled=busy || !on && (ready && fits || !ready && fits && space && host.modelDownload==null) || on && !ready && space && host.modelDownload==null;
                    if((partial || ready) && !busy) UI.Symbol(row,598,19,32,"close","Удалить файлы модели",delegate {
                        if(!Confirm("Удалить "+model.name+" с этого компьютера? Если модель выбрана, включится Orbit Mini.","Удалить модель?"))return;
                        if(on) host.SelectBrain("mini");
                        try {store.Delete(model);host.modelStatus="Файлы модели удалены.";}
                        catch(Exception){host.modelStatus="Файлы заняты. Заверши запрос и попробуй снова.";}
                        RefreshModels();
                    },UI.Grey);
                }
                modelsList=List(body,stack,211,293);
                if(host.loadingModel!=null) {
                    status=UI.Text(body,host.modelStatus,5,525,470,14,cyan,true);
                    Btn(body,485,514,155,"Пауза",delegate{if(host.modelDownload!=null) host.modelDownload.Cancel();},false,amber);
                } else {
                    string detail=host.modelStatus??("Сейчас   ·   "+Model.Display(host.BrainKey));
                    status=Paragraph(body,5,516,465,52,detail,14,cyan);
                    var b=Btn(body,475,515,165,Model.Ollama(host.BrainKey)?"Ollama выбрана":"Своя Ollama",Connect,false,UI.Grey);
                    b.ToolTip="Подключить локальную модель qwen3.5:4b в Ollama";
                }
            }
        }
    }
}
