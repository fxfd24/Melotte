using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;

namespace Orbit {
    partial class Island {
        sealed class Shield {
            public CaptureSource Source;
            public readonly List<Box> Masks=new List<Box>();
            public Window Output;
            public Image Viewer;
            public ShieldImage Frame;
            public bool All=true,Paused,Emergency,SourceLost;
            public double Acquired,Next;
            public string Status="Проверяю первый кадр…";
            public int Revision;
            public CancellationTokenSource Work;
        }
        const string OutputTitle="Orbit — Эфир";
        Shield shield;
        bool readingFrame;
        readonly DispatcherTimer shieldTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(115)};

        void ShieldGuide() {
            if(shield!=null) {
                var current=shield;
                Say((current.SourceLost?"Источник изменился. Выбери окно заново. ":current.Paused?"Картинка закрыта. ":current.Output==null?"Предпросмотр включён. ":"Окно для OBS открыто. ")+
                    "В трансляции выбери «Захват окна» и строгое совпадение заголовка «"+OutputTitle+"». Исходное окно и монитор остаются без защиты.",
                    SectionButton("Перейти к изображению",Section.Shield),
                    Pick("Остановить показ",delegate {if(shield==current) StopShield();Say("Захват остановлен.");}));
                return;
            }
            Say("Сначала выбери одно окно. Распознаю текст на этом ПК и закрою найденные строки. Проверь результат и обведи вручную всё, что я пропустил.\n\nВ OBS нужно захватывать только окно «"+OutputTitle+"». Не показывай весь монитор. Ошибки распознавания возможны.",
                Pick("Попробовать на примере",delegate {
                    if(checking) return;
                    OpenCenter(Section.Shield);
                    if(shield==null) StartShield(new CaptureSource());
                },true),SectionButton("Выбрать окно для эфира",Section.Shield),
                ResourceButton("Захват окна в OBS","https://obsproject.com/kb/window-capture-sources"));
        }
        void StartShield(CaptureSource source) {
            if(checking || shield!=null || source==null || center==null || !center.IsVisible) return;
            shield=new Shield {Source=source};
            shield.Emergency=RegisterHotKey(hwnd,102,0x4003,0x48); // Ctrl+Alt+H, only while the shield is active
            shieldTimer.Tick+=CaptureNext;
            shieldTimer.Start();ChatStatus(null);
            center.RefreshShield();
            CaptureNext(this,EventArgs.Empty);
        }
        void AdvanceShield(Shield session,string status) {
            session.Revision++;
            if(session.Work!=null) session.Work.Cancel();
            session.Frame=null;session.Status=status;session.Next=0;
            if(session.Viewer!=null) session.Viewer.Source=null;
            if(center!=null) center.ShowFrame();
        }
        void CoverShield(bool lost=false) {
            var s=shield;
            if(s==null || s.SourceLost || s.Paused && !lost) return;
            shieldTimer.Stop();
            s.SourceLost=lost;s.Paused=true;
            AdvanceShield(s,lost?CaptureSource.Stale:"Кадр скрыт. Захват на паузе.");
            if(center!=null) center.RefreshShield();
        }
        void ResumeShield(Shield s) {
            if(s!=shield || !s.Paused || s.SourceLost) return;
            if(!s.Source.Valid()) {CoverShield(true);return;}
            if(s.Output!=null && s.Output.WindowState==WindowState.Minimized) s.Output.WindowState=WindowState.Normal;
            s.Paused=false;AdvanceShield(s,"Снова проверяю…");
            shieldTimer.Start();
            if(center!=null) center.RefreshShield();
        }
        void StopShield() {
            if(shield==null) return;
            var old=shield;
            shield=null;old.Paused=true;
            shieldTimer.Stop();shieldTimer.Tick-=CaptureNext;
            if(old.Emergency) UnregisterHotKey(hwnd,102);
            AdvanceShield(old,"Показ завершён.");
            var output=old.Output;old.Output=null;
            if(output!=null) output.Close();
            if(center!=null) center.RefreshShield();
            ChatStatus(null);
        }
        void EndPreview() {
            if(shield!=null && shield.Output==null) StopShield();
        }
        bool FrameCurrent(Shield session) {
            return shield==session && !session.Paused && session.Frame!=null && Now-session.Acquired<2 && session.Source.Valid();
        }
        void PublishShield() {
            var s=shield;
            if(s==null || checking || !FrameCurrent(s) || s.Output!=null) return;
            var img=new Image {Stretch=Stretch.Uniform,Source=s.Frame.Masked};
            var bounds=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min(bounds.Width*.66/s.Source.Width,bounds.Height*.7/s.Source.Height));
            var output=new Window {Title=OutputTitle,Background=Brushes.Black,Content=img,Icon=Artwork.Logo(64,true),
                Width=Math.Max(238,s.Source.Width*scale+16),Height=Math.Max(165,s.Source.Height*scale+39),
                WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowActivated=false};
            s.Viewer=img;s.Output=output;
            output.Closed+=delegate {if(shield==s && s.Output==output) {s.Output=null;StopShield();}};
            output.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape) {CoverShield();e.Handled=true;}
            };
            output.StateChanged+=delegate{if(output.WindowState==WindowState.Minimized && shield==s) CoverShield();};
            try {output.Show();}
            catch(Exception) {s.Output=null;img.Source=null;CoverShield();return;}
            if(center!=null) center.RefreshShield();
        }
        async void CaptureNext(object sender,EventArgs ignored) {
            var s=shield;
            if(s==null || s.Paused || checking) return;
            if(s.Output==null && (center==null || !center.IsVisible || center.WindowState==WindowState.Minimized)) {StopShield();return;}
            if(!s.Source.Valid()) {CoverShield(true);return;}
            if(s.Frame!=null && Now-s.Acquired>=2) {
                AdvanceShield(s,"Кадр задержался. Изображение скрыто до следующей проверки.");
            }
            if(readingFrame || Now<s.Next) return;
            // Do not queue more work if a foreign application stalls PrintWindow.
            readingFrame=true;
            var source=s.Source;
            bool maskAll=s.All;
            int id=s.Revision;
            var masks=s.Masks.ToArray();
            var token=s.Work=new CancellationTokenSource();
            double startedAt=Now;
            try {
                var verified=await Task.Run(()=>Masker.Snapshot(source,maskAll,masks,token.Token),token.Token);
                if(shield!=s || id!=s.Revision || token.IsCancellationRequested || s.Paused) return;
                if(!source.Valid()) {CoverShield(true);return;}
                if(Now-startedAt>1.95) throw new InvalidDataException("Проверка заняла больше двух секунд. Кадр скрыт.");
                s.Frame=verified;s.Acquired=startedAt;
                s.Status="Масок "+verified.Count+"   ·   обработка "+verified.TimeMs.ToString("0")+" мс";
                if(s.Viewer!=null) s.Viewer.Source=verified.Masked;
                if(center!=null) center.ShowFrame();
            } catch(Exception error) {
                if(shield!=s || id!=s.Revision || token.IsCancellationRequested) return;
                if(error is InvalidDataException && error.Message==CaptureSource.Stale) {CoverShield(true);return;}
                AdvanceShield(s,error is InvalidDataException?error.Message:"Не удалось проверить изображение. Кадр скрыт.");
            } finally {
                s.Work=null;token.Dispose();readingFrame=false;
                s.Next=Now+(s.Frame==null?.8:Lite?.58:source.Demo?.55:.035);
            }
        }
    }
}
