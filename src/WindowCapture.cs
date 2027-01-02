using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;

namespace Orbit {
    // Re-check the approved window before capture, throughout model startup
    // and after the answer. Never fall back to copying the desktop.
    sealed class WindowCapture : IDisposable {
        readonly WindowPermit permit;
        readonly string goal,key;
        readonly Scene expected;
        public WindowPicture Picture {get;private set;}
        internal WindowCapture(Scene scene,WindowPermit permission,string request,string model) {
            expected=scene;permit=permission;goal=request;key=model;
            Check(scene);
        }
        internal void Check(Scene scene) {
            if(permit==null || !permit.CanLocate(scene,goal,key) || scene.App!=expected.App ||
                scene.Bounds!=expected.Bounds || scene.Context!=expected.Context)
                throw new InvalidDataException("Содержимое или границы окна изменились. Остановился.");
        }
        internal void Attach(Bitmap image,int x,int y,Scene view,CancellationToken cancel) {
            Check(view);
            var box=new Rect(x,y,image.Width,image.Height);
            DesktopActions.CheckPicture(view,box,cancel);
            Picture=new WindowPicture(image,x,y,view,permit,goal,cancel);
            Picture.LiveCheck=delegate {DesktopActions.CheckPicture(view,box,cancel);};
        }
        public void Dispose() {
            if(Picture!=null) Picture.Dispose();
            Picture=null;
        }
    }

    internal static partial class DesktopActions {
        internal static void CheckPicture(Scene view,Rect bounds,CancellationToken cancel) {
            CheckFront(view.App,cancel);
            Frame frame;
            if(!GetWindowRect(view.App.Window,out frame) || frame.Left!=bounds.Left || frame.Top!=bounds.Top ||
                frame.Right!=bounds.Right || frame.Bottom!=bounds.Bottom || Caption(view.App)!=view.Title)
                throw new InvalidDataException(Stale);
        }
        internal static WindowCapture ApprovedPicture(Scene view,WindowPermit permission,string goal,string model,CancellationToken cancel,
            Dictionary<string,System.Windows.Automation.AutomationElement> elements=null) {
            cancel.ThrowIfCancellationRequested();
            var capture=new WindowCapture(view,permission,goal,model);
            try {
                Capture(view.App,true,elements,cancel,false,capture);
                capture.Picture.Validate(model);
                return capture;
            } catch {capture.Dispose();throw;}
        }
    }
}
