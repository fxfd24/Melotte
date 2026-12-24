using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Orbit {
    partial class Island {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out RECT rc);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT cursor);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int n);
        [StructLayout(LayoutKind.Sequential)] struct RECT {public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] struct POINT {public int x,y;}
        IntPtr hwnd;
        bool hotKey,menuOpen,movingWindow;
        double dpi=1;
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip menu;
        Forms.ToolStripMenuItem hideItem;
        Drawing.Icon trayIcon;
        Forms.Screen Display {
            get {
                var screens=Forms.Screen.AllScreens;
                if (prefs.Monitor<0 || prefs.Monitor>=screens.Length) prefs.Monitor=0;
                return screens[prefs.Monitor];
            }
        }
        void Place() {
            using (var ctx=Drawing.Graphics.FromHwnd(IntPtr.Zero)) dpi=ctx.DpiX/96.0;
            var bounds=Display.WorkingArea;
            double scale=new[]{.85,1.0,1.15}[prefs.Scale];
            scale=Math.Min(scale,Math.Min((bounds.Width/dpi-12)/Wide,(bounds.Height/dpi-24)/AssistantTall));
            scale=Math.Max(.35,scale);
            Width=Math.Ceiling(Wide*scale);Height=Math.Ceiling(AssistantTall*scale);
            stage.RenderTransform=new ScaleTransform(scale,scale);
            double center=(bounds.Left+bounds.Width*prefs.Anchor)/dpi;
            Left=Math.Round(Math.Max(bounds.Left/dpi,Math.Min(bounds.Right/dpi-Width,center-Width/2)));
            Top=Math.Round(prefs.Bottom?bounds.Bottom/dpi-Height-10:bounds.Top/dpi+10);
        }
        void DragHandle(FrameworkElement el,bool click) {
            el.Cursor=click?Cursors.Hand:Cursors.SizeWE;
            POINT down=new POINT();double startLeft=0;
            el.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if (e.Handled || (!click && e.GetPosition(el).X>217)) return;
                if (!GetCursorPos(out down)) return;
                startLeft=Left;
                movingWindow=false;el.CaptureMouse();e.Handled=true;
            };
            el.MouseMove+=delegate(object sender,MouseEventArgs e) {
                if (!el.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed) return;
                POINT pos;
                if (!GetCursorPos(out pos) || (!movingWindow && Math.Abs(pos.x-down.x)<5*dpi)) return;
                movingWindow=true;
                var area=Display.WorkingArea;
                double left=startLeft+(pos.x-down.x)/dpi;
                double middle=(area.Left+area.Width/2.0)/dpi-Width/2;
                if (Math.Abs(left-middle)<9) left=middle;
                Left=Math.Max(area.Left/dpi,Math.Min(area.Right/dpi-Width,left));
                prefs.Anchor=((Left+Width/2)*dpi-area.Left)/area.Width;
            };
            el.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if (!el.IsMouseCaptured) return;
                bool moved=movingWindow;
                el.ReleaseMouseCapture();
                if (moved) Save();
                else if (click) {
                    if (alarm) ClearAlarm();else if(bannerLink.HasValue) OpenCenter(bannerLink.Value);else OpenAssistant(false);
                }
                e.Handled=true;
            };
            el.LostMouseCapture+=delegate {movingWindow=false;};
        }
        void InitNative() {
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(HandleMessage);
            hotKey=RegisterHotKey(hwnd,99,0x4003,0x4F); // MOD_NOREPEAT, Ctrl+Alt+O
            voiceKey=RegisterHotKey(hwnd,100,0x4003,0x20);
            ShowVoiceKey();
            hint.Text=hotKey?"Ctrl + Alt + O    ·    Открыть Orbit":"Orbit   ·   Ctrl + Alt + O занято";
        }
        IntPtr HandleMessage(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            if (msg==0x06 && (wp.ToInt64()&65535)!=0 && lp!=IntPtr.Zero && lp!=hwnd) previousApp=lp;
            if(msg==0x312 && wp.ToInt32()==102 && shield!=null) {
                handled=true;CoverShield();
            } else if (msg==0x312 && wp.ToInt32()==101 && flight!=null) {
                handled=true;EditCommand();
            } else if (msg==0x312 && wp.ToInt32()==100) {
                handled=true;
                OpenAssistant(true);
            } else if (msg==0x312 && wp.ToInt32()==99) {
                handled=true;
                if (!IsVisible || !expanded) BringBack();else ClosePanel();
            } else if (msg==0x7E || (msg==0x1A && wp.ToInt32()==47)) {
                Dispatcher.BeginInvoke(new Action(Place));
            } else if (msg==0x84 && IsVisible) {
                // Inactive transparent pixels must not obstruct underlying windows.
                long v=lp.ToInt64();
                var pt=surface.PointFromScreen(new Point((short)(v&65535),(short)((v>>16)&65535)));
                if (!clip.FillContains(pt)) {handled=true;return new IntPtr(-1);}
            }
            return IntPtr.Zero;
        }
        void CheckFullscreen() {
            if (hidden || flight!=null) return;
            bool next=false;
            IntPtr fg=GetForegroundWindow();
            RECT r;
            if (prefs.FullScreen && fg!=IntPtr.Zero && fg!=hwnd && fg!=GetDesktopWindow() && fg!=GetShellWindow()
                && !IsIconic(fg) && GetWindowRect(fg,out r)) {
                var screen=Display.Bounds;
                next=r.Left<=screen.Left && r.Top<=screen.Top && r.Right>=screen.Right && r.Bottom>=screen.Bottom;
                if (next) {
                    var name=new System.Text.StringBuilder(128);
                    GetClassName(fg,name,name.Capacity);
                    next=name.ToString()!="WorkerW" && name.ToString()!="Progman";
                }
            }
            if (fullScreen==next) return;
            fullScreen=next;
            if (next) {ClearNotice();Hide();}
            else Show();
        }
        public void BringBack() {
            hidden=false;fullScreen=false;
            if (hideItem!=null) hideItem.Text="Скрыть островок";
            if (!IsVisible) Show();
            Activate();
            OpenAssistant(false);
        }
        void MakeTray() {
            trayIcon=Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray=new Forms.NotifyIcon {Icon=trayIcon,Text=hotKey?"Orbit  ·  Ctrl + Alt + O":"Orbit"};
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) {if (e.Button==Forms.MouseButtons.Left) BringBack();};
            tray.BalloonTipClicked+=delegate{if(newsBalloon) OpenCenter(Section.Updates);else BringBack();};
            menu=new Forms.ContextMenuStrip();
            menu.Opening+=delegate{menuOpen=true;};
            menu.Closed+=delegate{menuOpen=false;};
            menu.Items.Add("Чат с Орби",null,delegate{OpenAssistant(false);});
            menu.Items.Add("Виджеты",null,delegate{BringBack();Switch(lastPage);});
            menu.Items.Add("Защита эфира",null,delegate{OpenCenter(Section.Shield);});
            menu.Items.Add("Внешний вид",null,delegate{OpenCenter(Section.Appearance);});
            menu.Items.Add("Модели и навыки",null,delegate{OpenCenter(Section.Models);});
            menu.Items.Add("Режим работы",null,delegate{OpenCenter(Section.Performance);});
            menu.Items.Add("Обновления  ·  "+ReleaseInfo.Version,null,delegate{OpenCenter(Section.Updates);});
            menu.Items.Add("Настройки",null,delegate{BringBack();Switch(Page.Options);});
            menu.Items.Add("Вернуть в центр",null,delegate{
                prefs.Monitor=Array.FindIndex(Forms.Screen.AllScreens,s=>s.Primary);prefs.Bottom=false;prefs.Anchor=.5;
                Rebuild();BringBack();
            });
            hideItem=new Forms.ToolStripMenuItem("Скрыть островок");
            hideItem.Click+=delegate {
                if (hidden) BringBack();
                else {
                    hidden=true;ClearNotice();ClosePanel();Hide();
                    hideItem.Text="Показать островок";
                }
            };
            menu.Items.Add(hideItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Выйти",null,delegate{Close();});
            tray.ContextMenuStrip=menu;
            tray.Visible=true;
        }
        void Balloon(string title,string text) {
            newsBalloon=false;
            if (tray!=null) tray.ShowBalloonTip(4500,title,text,Forms.ToolTipIcon.Info);
        }
        void DisposeNative() {
            if (hotKey) UnregisterHotKey(hwnd,99);
            if (voiceKey) UnregisterHotKey(hwnd,100);
            if (tray!=null) {tray.Visible=false;tray.Dispose();}
            if (trayIcon!=null) trayIcon.Dispose();
            if (menu!=null) menu.Dispose();
        }
    }
}
