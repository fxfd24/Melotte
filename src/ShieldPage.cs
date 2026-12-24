using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Box=System.Drawing.Rectangle;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            Image protectedView;
            TextBlock shieldHint,shieldLabel;
            Button openBroadcast;
            Shield previewOwner;
            internal void RefreshShield() {
                if(!gone && active==Section.Shield) Page(Section.Shield,false);
            }
            internal void ShowFrame() {
                var s=host.shield;
                if(gone || active!=Section.Shield || protectedView==null || s==null || s!=previewOwner) return;
                protectedView.Source=s.Frame==null?null:s.Frame.Masked;
                shieldLabel.Text=s.Frame==null?s.Status:"";
                shieldHint.Text=s.Frame==null?"Изображение скрыто":s.Status;
                shieldHint.Foreground=s.Frame==null?amber:green;
                if(openBroadcast!=null) openBroadcast.IsEnabled=s.Frame!=null && !s.Paused;
            }
            void ShieldPage() {
                var s=host.shield;
                protectedView=null;previewOwner=null;openBroadcast=null;
                Heading("Защита эфира",s==null?"Закрой текст в одном окне перед показом зрителям. Распознавание работает на ПК.":
                    (s.Source.Demo?"Учебный пример   ·   ":"")+(s.Output==null?"Предпросмотр. Проверь каждую область.":"Окно для OBS открыто. ")+
                    (s.Emergency?"   Ctrl + Alt + H скроет кадр.":"   Быстрая клавиша недоступна."));
                if(s==null) {ShieldIntro();return;}
                previewOwner=s;
                var area=UI.Box(body,0,37,640,296);
                UI.Panel(area,0,0,640,296,15,Brushes.Black);
                double scale=Math.Min(630.0/s.Source.Width,286.0/s.Source.Height);
                double w=s.Source.Width*scale,h=s.Source.Height*scale;
                var stage=UI.Box(area,(640-w)/2,(296-h)/2,w,h);
                stage.Background=UI.Clear;
                protectedView=UI.Put(stage,new Image {Width=w,Height=h,Stretch=Stretch.Fill,IsHitTestVisible=false},0,0);
                shieldLabel=Paragraph(area,66,119,508,76,"",15,sideInk);
                shieldLabel.TextAlignment=TextAlignment.Center;
                var mask=UI.Panel(stage,0,0,0,0,0,UI.Dark);
                mask.BorderBrush=cyan;mask.BorderThickness=new Thickness(1.5);
                mask.IsHitTestVisible=false;UI.Show(mask,false);
                stage.Cursor=Cursors.Cross;
                UI.Name(stage,"Протяни мышью по изображению, чтобы закрыть область");
                ToolTipService.SetInitialShowDelay(stage,2700);
                Point start=new Point();
                stage.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                    if(s!=host.shield || s.Frame==null || s.Paused || s.Masks.Count>=24) return;
                    start=e.GetPosition(stage);
                    if(!stage.CaptureMouse()) return;
                    mask.Width=mask.Height=0;UI.Show(mask,true);e.Handled=true;
                };
                stage.MouseMove+=delegate(object sender,MouseEventArgs e) {
                    if(!stage.IsMouseCaptured) return;
                    var pt=e.GetPosition(stage);
                    double x=Math.Min(w,Math.Max(0,pt.X)),y=Math.Min(h,Math.Max(0,pt.Y));
                    Canvas.SetLeft(mask,Math.Min(start.X,x));Canvas.SetTop(mask,Math.Min(start.Y,y));
                    mask.Width=Math.Abs(start.X-x);mask.Height=Math.Abs(start.Y-y);
                };
                stage.LostMouseCapture+=delegate {UI.Show(mask,false);};
                stage.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                    if(!stage.IsMouseCaptured) return;
                    stage.ReleaseMouseCapture();e.Handled=true;
                    if(s!=host.shield || s.Frame==null || s.Paused || mask.Width<3 || mask.Height<3) return;
                    var left=Canvas.GetLeft(mask);var top=Canvas.GetTop(mask);
                    var box=Box.FromLTRB(Math.Max(0,(int)(left/scale)-2),Math.Max(0,(int)(top/scale)-2),
                        Math.Min(s.Source.Width,(int)Math.Ceiling((left+mask.Width)/scale)+2),
                        Math.Min(s.Source.Height,(int)Math.Ceiling((top+mask.Height)/scale)+2));
                    s.Masks.Add(box);
                    host.AdvanceShield(s,"Накладываю маску…");RefreshShield();
                };
                shieldHint=UI.Text(body,"",3,345,389,13.4,green,true);
                UI.Text(body,"Вручную   "+s.Masks.Count+" / 24",409,345,112,13,UI.Grey,true);
                Btn(body,522,338,118,"Отменить",delegate {
                    if(s!=host.shield || s.Masks.Count==0) return;
                    if(s.Output!=null && !Confirm("После снятия маски содержимое области может стать видимым. Удалить последнюю маску?","Снять маску?")) return;
                    s.Masks.RemoveAt(s.Masks.Count-1);host.AdvanceShield(s,"Обновляю изображение…");RefreshShield();
                },false,UI.Grey,32).IsEnabled=s.Masks.Count>0 && !s.Paused;
                Btn(body,0,379,265,s.All?"Скрываю весь найденный текст":"Только возможные секреты",delegate {
                    if(s!=host.shield || s.Paused) return;
                    if(s.All && !Confirm("Выборочный режим ищет почту, телефоны, адреса и поля паролей. Он может пропустить личные данные. Проверь маски перед показом. Переключиться?","Скрывать только возможные секреты?")) return;
                    s.All=!s.All;host.AdvanceShield(s,"Повторно проверяю текст…");RefreshShield();
                },false,s.All?cyan:amber,38).IsEnabled=!s.Paused && s.Output==null;
                Btn(body,277,379,171,s.Paused?"Возобновить":"Скрыть кадр",delegate {
                    if(s!=host.shield) return;
                    if(!s.Paused) host.CoverShield();
                    else {
                        if(s.Output!=null && s.Output.WindowState==WindowState.Minimized) s.Output.WindowState=WindowState.Normal;
                        s.Paused=false;host.AdvanceShield(s,"Снова проверяю…");RefreshShield();
                    }
                },false,amber,38);
                Btn(body,460,379,180,"Остановить",host.StopShield,false,UI.White,38);
                Paragraph(body,3,428,630,56,"Обведи мышью всё, что я пропустил. Маски закреплены на месте и не следуют за текстом при прокрутке. Проверь кадр в OBS перед эфиром.",13.8);
                if(s.Output==null) openBroadcast=Btn(body,0,490,261,"Открыть окно для OBS",delegate{
                    if(s!=host.shield || !host.FrameCurrent(s)) return;
                    if(Confirm("В OBS выбери «Захват окна» и точное совпадение заголовка «"+OutputTitle+"». Отключи захват монитора и исходного окна. Маски могут пропустить текст, QR-коды и изображения. Открыть проверенное окно?","Подготовить источник?"))
                        host.PublishShield();
                },true,null,43);
                else Btn(body,0,490,261,"Показать окно для OBS",delegate {
                    if(s.Output==null) return;
                    s.Output.WindowState=WindowState.Normal;s.Output.Activate();
                },false,cyan,43);
                Paragraph(body,276,489,358,67,"OBS → Захват окна → «"+OutputTitle+"».\nСовпадение заголовка должно быть точным. Монитор остаётся без защиты.",13.1);
                ShowFrame();
            }
            void ShieldIntro() {
                var top=Card(body,37,232);
                UI.Put(top,UI.Icon("shield",27,cyan),19,19);
                UI.Text(top,"Сначала проверь кадр",60,17,547,19.5,UI.White,true);
                Paragraph(top,21,59,600,103,"Орби использует распознавание текста Windows. Я закрою найденные строки и покажу результат. Выдели мышью области, которые нужно скрыть всегда. Потом откроем отдельное окно для OBS.",15);
                Btn(top,20,167,231,"Выбрать окно",ShieldWindows,true,null,43);
                Btn(top,265,167,232,"Учебный пример",delegate{host.StartShield(new CaptureSource());},false,cyan,43);
                var rules=Card(body,283,265);
                UI.Text(rules,"Что важно для эфира",21,17,567,17.8,UI.White,true);
                Paragraph(rules,21,57,600,152,
                    "1. В OBS выбирай только «Захват окна» с точным заголовком «"+OutputTitle+"». Монитор и оригинал остаются видимыми.\n\n"+
                    "2. Распознавание иногда пропускает строки, коды и картинки. Для чувствительных данных используй ручные маски.\n\n"+
                    "3. Если кадр нельзя проверить, картинка гаснет. Файлы с записью не создаются.",14);
                Btn(rules,21,213,225,"Инструкция OBS ↗",delegate{Link("https://obsproject.com/kb/window-capture-sources");},false,UI.Grey,36);
            }
            void ShieldWindows() {
                if(host.checking || host.shield!=null) return;
                body.Children.Clear();
                Heading("Выбери одно окно","В списке только видимые окна. Предпросмотр начнётся после подтверждения.");
                var list=new StackPanel();
                var sources=CaptureSource.Windows(host.Lite);
                foreach(var source in sources) {
                    var row=UI.Box(null,0,0,640,62);list.Children.Add(row);
                    var face=UI.Box(null,0,0,636,55);face.IsHitTestVisible=false;
                    UI.Text(face,source.Name,16,15,461,15,UI.White,true);
                    UI.Text(face,source.Width+" × "+source.Height,473,17,112,13,UI.Grey,false,TextAlignment.Right);
                    UI.Put(face,UI.Icon("arrow",19,cyan),600,16);
                    UI.Button(row,0,0,638,55,face,source.Name,delegate{
                        if(!Confirm("Начать локальную проверку этого окна?\n\n"+source.Name+
                            "\n\nБуду получать изображение и распознавать текст в памяти. Смена заголовка или размера прервёт показ. Проверь результат до подключения OBS.","Разрешить предпросмотр?")) return;
                        if(!source.Valid()) {MessageBox.Show(this,CaptureSource.Stale,"Orbit");ShieldWindows();return;}
                        host.StartShield(source);
                    },card,14);
                }
                List(body,list,43,401);
                if(sources.Length==0) Paragraph(body,8,178,602,97,"Нет подходящих окон. Разверни нужное приложение, уменьши его размер и обнови список.",15);
                Paragraph(body,5,456,625,44,host.Lite?"В Lite подойдут окна до 2,4 млн пикселей. Не выбирай менеджер паролей.":"Не выбирай менеджер паролей и окна с секретами. Сначала попробуй учебный пример.",13.5);
                Btn(body,0,510,153,"Назад",RefreshShield);
                Btn(body,164,510,175,"Обновить список",ShieldWindows,true);
            }
        }
    }
}
