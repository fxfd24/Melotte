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
        void InitNative() {
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(HandleMessage);
            hotKey=RegisterHotKey(hwnd,99,0x4003,0x4F); // MOD_NOREPEAT, Ctrl+Alt+O
            voiceKey=RegisterHotKey(hwnd,100,0x4003,0x20);
            ApplyKeys();
            ShowVoiceKey();
            hint.Text=hotKey?"Ctrl + Alt + O    ·    Открыть Атлейру":"Сочетание Ctrl + Alt + O занято";
        }
        IntPtr HandleMessage(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            // WM_POWERBROADCAST / PBT_APMRESUMESUSPEND. Ignore unattended wakes.
            if(msg==0x218 && wp.ToInt64()==7 && started && !checking) QueueReturn(Now);
            // WM_MOUSEACTIVATE arrives before WPF takes focus. WM_ACTIVATE
            // may have no previous handle when the windows use different queues.
            if(msg==0x21) RememberBeforeFocus(GetForegroundWindow());
            if(msg==0x06 && (wp.ToInt64()&65535)!=0) RememberBeforeFocus(lp);
            if(msg==0x312 && wp.ToInt32()>=110 && wp.ToInt32()<110+ShortcutPages.Length) {
                handled=true;ShowToolKey(wp.ToInt32()-110);
            } else if(msg==0x312 && wp.ToInt32()==102 && shield!=null) {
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
                if(flight!=null) flight.Cancel();
                Dispatcher.BeginInvoke(new Action(delegate {FinishGesture(false);Place();Retarget();}));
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
            tray=new Forms.NotifyIcon {Icon=trayIcon,Text=hotKey?"Atleyra  ·  Ctrl + Alt + O":"Atleyra"};
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) {if (e.Button==Forms.MouseButtons.Left) BringBack();};
            tray.BalloonTipClicked+=delegate{if(newsBalloon) OpenCenter(Section.Updates);else if(deskBalloon) OpenCenter(Section.Desk);else BringBack();};
            menu=new Forms.ContextMenuStrip();
            menu.Opening+=delegate{menuOpen=true;};
            menu.Closed+=delegate{menuOpen=false;};
            menu.Items.Add("Чат с Айлби",null,delegate{OpenAssistant(false);});
            menu.Items.Add("Плеер и таймер",null,delegate{BringBack();Switch(lastPage);});
            menu.Items.Add("Телефон",null,delegate{OpenCenter(Section.Phone);});
            menu.Items.Add("Продолжить позже",null,delegate{OpenCenter(Section.Desk);});
            menu.Items.Add("Виджеты",null,delegate{OpenCenter(Section.Tools);});
            menu.Items.Add("Внешний вид",null,delegate{OpenCenter(Section.Appearance);});
            menu.Items.Add("Модели",null,delegate{OpenCenter(Section.Models);});
            menu.Items.Add("Обновления  ·  "+ReleaseInfo.Version,null,delegate{OpenCenter(Section.Updates);});
            menu.Items.Add("Настройки",null,delegate{OpenCenter(Section.Home);});
            menu.Items.Add("Вернуть в центр",null,delegate{
                prefs.Monitor=Array.FindIndex(Forms.Screen.AllScreens,s=>s.Primary);DockAt(.5,false);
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
            newsBalloon=false;deskBalloon=false;
            if (tray!=null) tray.ShowBalloonTip(4500,title,text,Forms.ToolTipIcon.Info);
        }
        void DisposeNative() {
            FreeKeys();
            if (hotKey) UnregisterHotKey(hwnd,99);
            if (voiceKey) UnregisterHotKey(hwnd,100);
            if (tray!=null) {tray.Visible=false;tray.Dispose();}
            if (trayIcon!=null) trayIcon.Dispose();
            if (menu!=null) menu.Dispose();
        }
    }
}
