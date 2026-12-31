using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using Microsoft.Win32;

namespace Orbit {
    partial class Island {
        Release release;
        double nextUpdate;
        CancellationTokenSource updateCheck,updateFetch,artFetch;
        string updateStatus,prepared,newsPath;
        bool newsBalloon,backgroundDownload,checkedCurrent;
        double checkCostAt;
        void AllowChecks(bool allow) {
            prefs.AutoUpdates=allow;
            if(!allow) {
                prefs.AutoDownload=false;
                if(updateCheck!=null) updateCheck.Cancel();
                if(backgroundDownload && updateFetch!=null) updateFetch.Cancel();
            }
            nextUpdate=0;Save();
        }
        void AllowDownload(bool allow) {
            if(Distribution.Store || prefs.ReadFailed) return;
            prefs.AutoDownload=allow;
            if(allow) {prefs.AutoUpdates=true;prefs.HoldDownload="";nextUpdate=0;}
            else if(backgroundDownload && updateFetch!=null) updateFetch.Cancel();
            Save();
            if(allow) PrepareAutomatically();
        }
        void PrepareAutomatically() {
            if(checking || updateFetch!=null || updateCheck!=null || release==null ||
                !UpdatePolicy.CanPrepare(prefs,release.Number,prepared,Distribution.Store,Distribution.Preview)) return;
            long size=Release.Installed?release.installer.size:release.PortableFile.size;
            if(!UpdatePolicy.EnoughSpace(size)) {updateStatus="Мало места для фоновой загрузки";return;}
            if(!UpdatePolicy.FreeNetwork()) {updateStatus="Жду сеть без лимита трафика";return;}
            DownloadUpdate(release,true);
        }
        internal void ScheduleUpdate() {
            if(Distribution.Store || Distribution.Preview || !prefs.AutoUpdates || checking) return;
            if(backgroundDownload && updateFetch!=null && Now>=checkCostAt) {
                checkCostAt=Now+5;
                if(!UpdatePolicy.FreeNetwork()) updateFetch.Cancel();
            }
            if(nextUpdate==0) nextUpdate=Now+25+new Random().Next(60);
            if(Now<nextUpdate || updateCheck!=null || updateFetch!=null) return;
            CheckUpdate(false);
        }
        async void CheckUpdate(bool manual) {
            if(Distribution.Store || checking || updateCheck!=null || updateFetch!=null) return;
            nextUpdate=Now+6*3600;
            bool verified=false;checkedCurrent=false;
            var cts=updateCheck=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            updateStatus="Проверяю стабильную версию…";
            if(center!=null) center.RefreshUpdate();
            try {
                var found=await Task.Run(()=>Release.Check(cts.Token),cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                if (release==null || release.Number!=found.Number) {
                    if(artFetch!=null) artFetch.Cancel();
                    newsPath=prepared=null;
                }
                release=found.Available?found:null;
                verified=true;checkedCurrent=!found.Available;
                updateStatus=release==null?"У тебя последняя версия":prepared==found.Number?"Обновление готово · "+found.Number:"Доступна версия "+found.Number;
                if(release!=null && prefs.AutoUpdates && !manual && prefs.SkipVersion!=found.Number && prefs.LastNotice!=found.Number) {
                    prefs.LastNotice=found.Number;Save();
                    if(!expanded && !hidden && !alarm && !fullScreen && !hasBanner) {
                        Banner("drop","Доступен Atleyra "+found.Number,found.notes.title,9);
                        bannerLink=Section.Updates;
                    }
                    Balloon("Доступен Atleyra "+found.Number,found.notes.title+"  ·  Посмотреть изменения");
                    newsBalloon=true;
                }
            } catch(OperationCanceledException) {updateStatus="Проверка остановлена.";}
            catch(System.Security.Cryptography.CryptographicException) {
                updateStatus="Не удалось подтвердить подпись. Файл отклонён.";
            } catch(InvalidDataException) {updateStatus="Описание выпуска повреждено. Повтори проверку позже.";}
            catch(Exception) {updateStatus="Не удалось проверить версию. Проверь интернет.";}
            finally {
                updateCheck=null;cts.Dispose();
                if(verified) PrepareAutomatically();
                if(center!=null) center.RefreshUpdate();
            }
        }
        async void FetchNews(Release source) {
            if(Distribution.Store || checking || source==null || artFetch!=null || newsPath!=null) return;
            var cts=artFetch=new CancellationTokenSource(TimeSpan.FromMinutes(2));
            try {
                string path=await Task.Run(()=>source.Fetch(Release.Art,null,cts.Token),cts.Token);
                if(!cts.IsCancellationRequested && source==release) {
                    newsPath=path;
                    if(center!=null) center.RefreshUpdate();
                }
            } catch(Exception) { /* Signed text is available even when illustrations are offline. */ }
            finally {
                artFetch=null;cts.Dispose();
                if(source!=release && center!=null && center.IsVisible && release!=null && newsPath==null) center.RefreshUpdate();
            }
        }
        void GetUpdate() {
            if(Distribution.Store || checking || release==null || !release.Available || updateCheck!=null) return;
            if(updateFetch!=null) {prefs.HoldDownload=release.Number;Save();updateFetch.Cancel();return;}
            var source=release;
            bool setup=Release.Installed;
            if(prepared==source.Number) {
                try {
                    if(setup) {
                        if(!AskUser("Atleyra закроется и запустит установщик "+source.Number+". Настройки и сохранённые чаты останутся на ПК. Таймер, секундомер и полка сбросятся. Продолжить?",
                            "Установить обновление?")) return;
                        using(var verified=source.VerifyBinary(true)) {
                            Process.Start(new ProcessStartInfo(verified.Name){UseShellExecute=false,WorkingDirectory=source.DirectoryName,Arguments="--upgrade"});
                        }
                        Close();
                    } else {
                        var picker=new SaveFileDialog {Filter="Приложение Atleyra|*.exe",FileName="Atleyra-"+source.Number+".exe",DefaultExt=".exe",OverwritePrompt=false};
                        dialog=true;
                        try {if(picker.ShowDialog(this)!=true) return;}
                        finally {dialog=false;}
                        using(var verified=source.VerifyBinary(false))
                        using(var copy=File.Open(picker.FileName,FileMode.CreateNew,FileAccess.Write)) verified.CopyTo(copy);
                        updateStatus="Копия сохранена. Закрой Atleyra и открой новый файл.";
                        if(center!=null) center.RefreshUpdate();
                    }
                } catch(IOException) {updateStatus="Файл занят или изменён. Выбери новое имя и повтори.";prepared=null;}
                catch(Exception) {updateStatus="Проверка или запуск не удались. Скачай обновление ещё раз.";prepared=null;}
                if(center!=null) center.RefreshUpdate();
                return;
            }
            DownloadUpdate(source,false);
        }
        // This path can prepare verified bytes only. Installation is entered
        // exclusively from a subsequent user click in GetUpdate.
        async void DownloadUpdate(Release source,bool automatic) {
            if(Distribution.Store || checking || updateFetch!=null || release!=source || !source.Available || prepared==source.Number) return;
            bool setup=Release.Installed;
            var cts=updateFetch=new CancellationTokenSource(TimeSpan.FromMinutes(10));
            backgroundDownload=automatic;checkCostAt=Now+4;
            updateStatus=automatic?"Загружаю в фоне…":"Скачиваю обновление…";
            if(center!=null) center.RefreshUpdate();
            try {
                var total=setup?source.installer.size:source.PortableFile.size;
                var progress=new Progress<long>(n=>{
                    if(updateFetch!=cts) return;
                    updateStatus=n==total?"Проверяю SHA-256 и версию…":"Скачиваю   ·   "+(100*n/total)+"%";
                    if(center!=null) center.UpdateProgress(updateStatus);
                });
                await Task.Run(delegate {
                    source.Fetch(setup?Release.Setup:Release.Portable,((IProgress<long>)progress).Report,cts.Token);
                    using(var file=source.VerifyBinary(setup)) {}
                },cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                if(automatic && !UpdatePolicy.CanPrepare(prefs,source.Number,prepared,Distribution.Store,Distribution.Preview)) return;
                updateStatus=setup?"Готово. Установить сейчас?":"Проверено. Сохрани новую копию";
                prepared=source.Number;
                if(automatic && !expanded && !fullScreen && !hidden && !alarm && !hasBanner) {
                    Banner("drop","Обновление готово",setup?"Открыть и установить":"Сохранить новую копию",9);
                    bannerLink=Section.Updates;
                }
            } catch(Exception) {updateStatus=cts.IsCancellationRequested?"Загрузка остановлена.":"Файл не загружен или не прошёл проверку.";}
            finally {backgroundDownload=false;updateFetch=null;cts.Dispose();if(center!=null) center.RefreshUpdate();}
        }
        sealed partial class Center {
            readonly DispatcherTimer artworkTick=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(230)};
            bool zoomStory,newsPaused,askDownload;
            BitmapSource[] frames;
            Image artImage;
            int artIndex,story;
            string storyVersion;
            TextBlock updateLine;
            void AnimateNews(object sender,EventArgs e) {
                if(!IsVisible || frames==null || frames.Length<2 || newsPaused) return;
                artImage.Source=frames[++artIndex%frames.Length];
            }
            void StopNews() {
                artworkTick.Stop();artworkTick.Tick-=AnimateNews;
                if(artImage!=null) artImage.Source=null;
                artImage=null;frames=null;
            }
            internal void RefreshUpdate() {
                if(gone) return;
                if(active==Section.Updates) Page(active,false);
                else if(active==Section.Home) RefreshUpdateButton();
            }
            internal void UpdateProgress(string text){if(active==Section.Updates && !gone && updateLine!=null) updateLine.Text=text;}
            void ChangeStory(int direction) {
                var news=host.release!=null && host.release.Available?host.release.notes:News.Installed;
                story=(story+direction+news.highlights.Length)%news.highlights.Length;
                newsPaused=false;
                Page(Section.Updates);
            }
            bool NewsKey(System.Windows.Input.Key key) {
                if(active!=Section.Updates) return false;
                if(askDownload) {
                    if(key==System.Windows.Input.Key.Escape) {askDownload=false;Page(active,false);return true;}
                    return false;
                }
                if(key==System.Windows.Input.Key.Escape && zoomStory) {zoomStory=false;Page(active,false);return true;}
                if(key==System.Windows.Input.Key.Left || key==System.Windows.Input.Key.Right) {
                    ChangeStory(key==System.Windows.Input.Key.Left?-1:1);return true;
                }
                return false;
            }
            void StoryArt(FeatureNote feature,bool newer,int x,int y,int w,int h) {
                var image=artImage=new Image {Stretch=System.Windows.Media.Stretch.Uniform,Source=host.logo,
                    Width=w-8,Height=h-8,IsHitTestVisible=false};
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(image,System.Windows.Media.BitmapScalingMode.HighQuality);
                UI.Name(image,feature.alt);
                UI.Button(body,x,y,w,h,image,(zoomStory?"Свернуть":"Увеличить")+"   ·   "+feature.alt,delegate {
                    if(frames==null || frames.Length==0) return;
                    zoomStory=!zoomStory;Page(active,false);
                },card,18);
                LoadImages(story,newer);
            }
            void StoryFocus(FeatureNote feature,bool newer,int count) {
                Heading(feature.title,"Иллюстрация "+(story+1)+" из "+count+"   ·   Стрелки переключают карточки, Esc возвращает к описанию");
                StoryArt(feature,newer,0,39,640,461);
                UI.Symbol(body,3,516,40,"back","Назад",delegate{ChangeStory(-1);},UI.White,line);
                Btn(body,52,516,150,"Дальше",delegate{ChangeStory(1);},false,UI.White,40);
                if(frames!=null && frames.Length>1 && host.Motion) {
                    var pause=Btn(body,211,516,171,newsPaused?"Продолжить":"Пауза",null,false,violet,40);
                    pause.Click+=delegate {
                        newsPaused=!newsPaused;
                        if(newsPaused) artworkTick.Stop();else artworkTick.Start();
                        pause.Content=newsPaused?"Продолжить":"Пауза";
                        UI.Name(pause,pause.Content.ToString());
                    };
                }
                Btn(body,409,516,230,"К описанию",delegate {zoomStory=false;Page(active,false);},true,null,40);
            }
            void LoadImages(int index,bool newer) {
                try {
                    if(newer && host.newsPath==null) {host.FetchNews(host.release);return;}
                    using(var input=newer?(Stream)File.OpenRead(host.newsPath):Embedded.Open("Art")) {
                        if(newer && Transfer.Digest(input,CancellationToken.None)!=host.release.art.sha256) return;
                        input.Position=0;
                        frames=News.Images(input,index,!host.Motion);
                    }
                    if(frames.Length==0) return;
                    artIndex=newsPaused && artIndex<frames.Length?artIndex:0;
                    artImage.Source=frames[artIndex];
                    if(frames.Length>1 && host.Motion && !host.checking) {
                        artworkTick.Tick+=AnimateNews;if(!newsPaused) artworkTick.Start();
                    }
                } catch(Exception) {frames=null;}
            }
            void UpdatesPage() {
                if(askDownload && !Distribution.Store) {
                    Heading("Обновления",null);
                    UI.Panel(body,0,19,640,311,24,card);
                    UI.Put(body,UI.Icon("drop",36,cyan),26,47);
                    UI.Text(body,"Загружать обновления заранее?",25,106,586,25,UI.White,true);
                    Paragraph(body,25,159,586,140,
                        "Атлейра будет проверять стабильный выпуск и загружать его с GitHub в сети без лимита. Сначала проверю подпись, версию и файл. "+
                        (Release.Installed?"Каждую установку ты подтверждаешь отдельно.":"Для переносной версии ты сам выбираешь, куда сохранить копию.")+
                        " Разрешение можно отозвать здесь в любой момент.",16);
                    Btn(body,0,354,202,"Не сейчас",delegate{askDownload=false;RefreshUpdate();},false,null,44);
                    Btn(body,213,354,295,"Разрешить автозагрузку",delegate {
                        askDownload=false;host.AllowDownload(true);RefreshUpdate();
                    },true,null,44);
                    return;
                }
                bool newer=host.release!=null && host.release.Available;
                var news=newer?host.release.notes:News.Installed;
                if(storyVersion!=news.version) {storyVersion=news.version;story=0;zoomStory=false;newsPaused=false;}
                var feature=news.highlights[story];
                int count=news.highlights.Length;
                if(zoomStory) {StoryFocus(feature,newer,count);return;}
                Heading("Обновления",host.VersionLabel+"   ·   "+(Distribution.Store?"Microsoft Store":Distribution.Preview?"Пробная сборка":"Стабильный канал")+"   ·   Windows x64");
                var top=Card(body,37,77,newer?UI.Tone("#163039","#CCF2EC"):card);
                string state=Distribution.Store?"Обновления из Microsoft Store":host.updateStatus??"Проверяй обновления здесь";
                updateLine=UI.Text(top,state,16,12,394,15,UI.White,true);
                updateLine.ToolTip=state;updateLine.IsHitTestVisible=true;
                UI.Text(top,Distribution.Store?"Загрузкой управляет магазин Windows":newer?"Описание выпуска подписано разработчиком":"Установку всегда запускаешь ты",16,39,385,13,UI.Grey);
                if(Distribution.Store) {
                    Btn(top,423,18,197,"Открыть магазин",delegate {
                        if(!host.checking && !Distribution.OpenSystemPage(true)) host.SettingsNotice("Открой Microsoft Store и перейди в библиотеку.","Обновления");
                    },true,null,41);
                } else if(newer) {
                    bool ready=host.prepared==news.version;
                    string label=host.updateFetch!=null?"Остановить":ready?(Release.Installed?"Установить":"Сохранить копию"):
                        "Скачать  "+Hardware.Bytes(Release.Installed?host.release.installer.size:host.release.PortableFile.size);
                    Btn(top,419,18,202,label,host.GetUpdate,true,null,41).IsEnabled=host.updateCheck==null;
                } else Btn(top,438,18,184,"Проверить",delegate{host.CheckUpdate(true);},true,null,41).IsEnabled=host.updateCheck==null;
                UI.Text(body,"Atleyra "+news.version+"   /   "+news.title,3,132,516,19,UI.White,true);
                DateTime date;
                string printed=DateTime.TryParseExact(news.date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out date)?date.ToString("d MMM yyyy",Russian):news.date;
                UI.Text(body,printed,513,136,125,14,UI.Dim,false,TextAlignment.Right);
                StoryArt(feature,newer,0,180,302,223);
                var description=new StackPanel {Width=312};
                description.Children.Add(new TextBlock{Text=feature.title,TextWrapping=TextWrapping.Wrap,FontSize=18,
                    FontWeight=FontWeights.SemiBold,Foreground=cyan,Margin=new Thickness(0,0,0,9)});
                description.Children.Add(new TextBlock{Text=feature.body,TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=20,Foreground=UI.White});
                description.Children.Add(new TextBlock{Text=feature.example,TextWrapping=TextWrapping.Wrap,FontSize=14,LineHeight=20,Foreground=UI.Grey,Margin=new Thickness(0,12,0,4)});
                var details=UI.Put(body,new ScrollViewer{Width=314,Height=269,Content=description,PanningMode=PanningMode.VerticalOnly,
                    Background=UI.Clear,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},319,176);
                var rail=UI.Panel(body,637,176,3,269,1.5,line);
                var thumb=UI.Panel(body,637,176,3,60,1.5,Artwork.Ink("#667994"));
                rail.IsHitTestVisible=thumb.IsHitTestVisible=false;
                details.ScrollChanged+=delegate {
                    thumb.Height=Math.Min(269,Math.Max(36,269*269/Math.Max(1,details.ExtentHeight)));
                    Canvas.SetTop(thumb,176+(269-thumb.Height)*details.VerticalOffset/Math.Max(1,details.ScrollableHeight));
                    UI.Show(rail,details.ScrollableHeight>1);UI.Show(thumb,details.ScrollableHeight>1);
                };
                UI.Symbol(body,3,413,37,"back","Назад",delegate{ChangeStory(-1);},UI.White,line);
                UI.Text(body,(story+1)+"  /  "+count,49,421,72,15,UI.White,true,TextAlignment.Center);
                Btn(body,135,413,166,"Дальше",delegate{ChangeStory(1);});
                UI.Panel(body,1,466,638,1,0,line);
                if(Distribution.Store) {
                    Paragraph(body,2,493,420,57,"Эта копия установлена через Microsoft Store. Настройки обновлений находятся в магазине.",14);
                    Btn(body,444,483,196,"Открыть в блоге",delegate{Link(Release.Home+"blog/"+news.version+"/");});
                    return;
                }
                bool auto=host.prefs.AutoDownload;
                Btn(body,0,483,208,host.prefs.AutoUpdates?"Автопроверка вкл.":"Автопроверка выкл.",delegate{
                    host.AllowChecks(!host.prefs.AutoUpdates);RefreshUpdate();
                },false,host.prefs.AutoUpdates?cyan:UI.Grey).IsEnabled=!host.prefs.ReadFailed;
                Btn(body,218,483,212,auto?"Автозагрузка вкл.":"Автозагрузка выкл.",delegate {
                    if(auto) host.AllowDownload(false);else askDownload=true;
                    RefreshUpdate();
                },false,auto?cyan:UI.Grey).IsEnabled=!host.prefs.ReadFailed;
                if(newer) Btn(body,218,528,212,host.prefs.SkipVersion==news.version?"Напоминать снова":"Пропустить выпуск",delegate{
                    host.prefs.SkipVersion=host.prefs.SkipVersion==news.version?"":news.version;
                    if(host.prefs.SkipVersion!="" && host.updateFetch!=null) host.updateFetch.Cancel();
                    host.prefs.LastNotice="";host.Save();RefreshUpdate();
                },false,UI.Grey);
                Btn(body,444,483,196,"Открыть в блоге",delegate{Link(Release.Home+"blog/"+news.version+"/");});
                if(newer) Btn(body,0,530,208,"Проверить ещё раз",delegate{host.CheckUpdate(true);},false,UI.Grey,32).IsEnabled=host.updateFetch==null && host.updateCheck==null;
                if(!newer) UI.Text(body,Distribution.Preview?"В пробной сборке фоновая загрузка приостановлена":Release.Installed?
                    "Перед установкой всегда спрошу разрешение":"Переносная версия   ·   сохраняется отдельным файлом",3,537,626,13,UI.Grey);
            }
        }
    }
}
