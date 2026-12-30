using System;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        Orbi panelPlanet,headerPlanet,miniPlanet,discPlanet,reviewBadge;
        bool animatingFaces;
        bool FaceMotion {get{return !checking && Motion && prefs.AnimateOrbi;}}
        Vector CursorDirection(Orbi actor) {
            POINT cursor;
            if(checking || !IsVisible || !actor.IsVisible || !GetCursorPos(out cursor)) return new Vector();
            try {
                var point=actor.PointFromScreen(new Point(cursor.x,cursor.y));
                return Orbi.Target(point.X-actor.Width*.5,point.Y-actor.Height*.5,actor.Width<80?64:124);
            } catch(InvalidOperationException) {return new Vector();}
        }
        void PlanetHandle(Canvas owner,string description) {
            UI.Name(owner,description+"  ·  Потяни, чтобы переместить островок");
            DragHandle(owner,true);
            // The canvas handles drag and tap. Give keyboard users an equivalent action.
            var shortcut=UI.Button(owner,0,0,owner.Width,owner.Height,"",description,delegate {
                if(IsChat) {ShowHistory(false);phraseBox.Focus();}
                else OpenAssistant(false);
            });
            shortcut.IsHitTestVisible=false;
        }
        void ConnectFaces() {
            discPlanet=discFace.Children.Count==0?null:discFace.Children[0] as Orbi;
            foreach(var face in new[]{headerPlanet,reviewBadge,workPlanet,panelPlanet,miniPlanet,smallPlanet,discPlanet})
                if(face!=null) face.Look=CursorDirection;
            RefreshFaces();
        }
        void RefreshFaces() {
            animatingFaces=FaceMotion;
            bool full=Model.Neural(BrainKey);
            if(panelPlanet!=null) panelPlanet.Set(full,Orbi.Mood.Ready,animatingFaces);
            if(miniPlanet!=null) miniPlanet.Set(full,Orbi.Mood.Ready,animatingFaces);
            if(discPlanet!=null) discPlanet.Set(full,Orbi.Mood.Ready,animatingFaces);
            if(smallPlanet!=null) smallPlanet.Set(full,Orbi.Mood.Ready,animatingFaces);
            if(bannerIcon!=null && bannerIcon.Child is Orbi) ((Orbi)bannerIcon.Child).Set(full,Orbi.Mood.Done,animatingFaces);
            if(!animatingFaces && Observing && !flight.Briefed) {progressTimer.Stop();ProgressFrame(1);}
            AnimateAgent();
        }
    }
}
