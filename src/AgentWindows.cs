using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace Orbit {
    internal static partial class DesktopActions {
        const string Stale="Окно или элемент изменился. Остановился до действия.";
        static readonly Regex PrivateField=new Regex(@"(?:парол|пин.код|плат[её]ж|одноразов|секретн|защитный код|password|passcode|credit card|security code|one.time|authenticator|terminal|консоль|командная строка)",RegexOptions.IgnoreCase);
        internal static bool PrivateLabel(string name) {return PrivateField.IsMatch(name??"");}
        static bool InputField(AutomationElement el,out string content) {
            content="";
            object value;
            if(el.TryGetCurrentPattern(ValuePattern.Pattern,out value)) {
                var info=((ValuePattern)value).Current;
                if(info.IsReadOnly) return false;
                content=info.Value;
                if(content==null) return false;
                if(content.Length>901) content=content.Substring(0,901);
                return true;
            }
            if(el.TryGetCurrentPattern(TextPattern.Pattern,out value)) {
                var doc=((TextPattern)value).DocumentRange;
                if(!Object.Equals(doc.GetAttributeValue(TextPattern.IsReadOnlyAttribute),false)) return false;
                content=doc.GetText(902);
                return content!=null;
            }
            return false;
        }
        // Fetch the public metadata in the same round trip as navigation.
        // Never prefetch values: inspect password/sensitive flags before reading a field.
        static CacheRequest Metadata() {
            var cache=new CacheRequest {TreeScope=TreeScope.Element,TreeFilter=Automation.ControlViewCondition};
            foreach(var p in new[] {
                AutomationElement.RuntimeIdProperty,AutomationElement.ProcessIdProperty,
                AutomationElement.IsOffscreenProperty,AutomationElement.IsPasswordProperty,
                AutomationElement.BoundingRectangleProperty,AutomationElement.ControlTypeProperty,
                AutomationElement.NameProperty,AutomationElement.HelpTextProperty,AutomationElement.AutomationIdProperty,
                AutomationElement.ClassNameProperty,AutomationElement.LocalizedControlTypeProperty,
                AutomationElement.HasKeyboardFocusProperty,AutomationElement.IsEnabledProperty,
                AutomationElement.IsKeyboardFocusableProperty,AutomationElement.IsScrollPatternAvailableProperty,
                AutomationElement.IsSelectionItemPatternAvailableProperty,AutomationElement.IsInvokePatternAvailableProperty
            }) cache.Add(p);
            return cache;
        }
        // Some providers expose only LabeledBy. Follow the relationship
        // inside this exact window and ignore labels from outside the viewport.
        static string VisibleLabel(AutomationElement field,AutomationElement root,DeskApp app,Rect bounds) {
            var label=field.GetCurrentPropertyValue(AutomationElement.LabeledByProperty,true) as AutomationElement;
            if(label==null) return "";
            var info=label.Current;
            if(info.ProcessId!=app.Pid || info.IsOffscreen || info.IsPassword || info.ControlType!=ControlType.Text ||
                !VisibleRow(bounds,info.BoundingRectangle)) return "";
            var parent=label;
            for(int n=0;n<18 && parent!=null;n++) {
                if(Automation.Compare(parent,root)) return AgentPlan.Short(info.Name,80);
                if(parent.Current.ProcessId!=app.Pid) break;
                parent=TreeWalker.RawViewWalker.GetParent(parent);
            }
            return "";
        }
        static ControlView InspectControl(AutomationElement el,AutomationElement root,DeskApp app,Rect bounds) {
            var info=el.Cached;
            if(info.ProcessId!=app.Pid || info.IsOffscreen || info.IsPassword) return null;
            var box=info.BoundingRectangle;
            if(box.IsEmpty || box.Width<3 || box.Height<3 || !bounds.IntersectsWith(box)) return null;
            var type=info.ControlType;
            bool field=type==ControlType.Edit || type==ControlType.Document;
            bool clickable=type==ControlType.Button || type==ControlType.ListItem || type==ControlType.MenuItem ||
                type==ControlType.CheckBox || type==ControlType.TabItem || type==ControlType.TreeItem ||
                type==ControlType.RadioButton || type==ControlType.Hyperlink || type==ControlType.ComboBox ||
                type==ControlType.DataItem || type==ControlType.SplitButton;
            string label=type==ControlType.ListItem?ControlView.RowName(info.Name):
                type==ControlType.TabItem?ControlView.TabName(info.Name):AgentPlan.Short(info.Name,130);
            if(field && label.Length==0) label=AgentPlan.Short(info.HelpText,80);
            if(field && label.Length==0) label=VisibleLabel(el,root,app,bounds);
            if(PrivateField.IsMatch(label+" "+info.AutomationId+" "+info.ClassName+(field?" "+info.HelpText:""))) return null;
            bool scroll=(bool)el.GetCachedPropertyValue(AutomationElement.IsScrollPatternAvailableProperty);
            if(!field && !clickable && !scroll && (label.Length==0 || type==ControlType.Pane || type==ControlType.Group)) return null;
            var item=new ControlView {Name=label,Kind=info.LocalizedControlType,Box=box,Focused=info.HasKeyboardFocus,
                Enabled=info.IsEnabled,Key=String.Join(".",(int[])el.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty)),Value="",Clickable=clickable && label.Length!=0,
                DataRow=type==ControlType.ListItem || type==ControlType.TreeItem || type==ControlType.DataItem,
                InvokableButton=type==ControlType.Button && (bool)el.GetCachedPropertyValue(AutomationElement.IsInvokePatternAvailableProperty),
                Tab=type==ControlType.TabItem,
                Activates=type==ControlType.ListItem && (bool)el.GetCachedPropertyValue(AutomationElement.IsInvokePatternAvailableProperty),
                Document=type==ControlType.Document};
            object pattern;
            if(field && info.IsEnabled && info.IsKeyboardFocusable) {
                string text;
                if(InputField(el,out text)) {item.Edit=true;item.Value=text;}
            }
            if(scroll && el.TryGetCurrentPattern(ScrollPattern.Pattern,out pattern)) item.Scroll=((ScrollPattern)pattern).Current.VerticallyScrollable;
            if((bool)el.GetCachedPropertyValue(AutomationElement.IsSelectionItemPatternAvailableProperty) &&
                el.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern)) {
                item.Selected=((SelectionItemPattern)pattern).Current.IsSelected;
                item.Selectable=type==ControlType.ListItem || type==ControlType.TabItem || type==ControlType.TreeItem;
            }
            if(label.Length==0 && !item.Edit && !item.Scroll) return null;
            return item;
        }
        static void CheckFront(DeskApp app,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            if(!ApprovedFront(app)) throw new InvalidDataException("Сменилось активное окно. Работа остановлена.");
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder buffer,int length);
        static string Caption(DeskApp app) {
            var s=new StringBuilder(240);
            GetWindowText(app.Window,s,s.Capacity);
            return AgentPlan.Short(s.ToString(),220);
        }
        public static Scene Observe(DeskApp app,bool visual,CancellationToken cancel,bool fallback=false) {
            return Capture(app,visual,null,cancel,fallback);
        }
        internal static bool VisibleRow(Rect viewport,Rect row) {
            var hit=Rect.Intersect(viewport,row);
            return !hit.IsEmpty && hit.Height>=3 && hit.Width>=3;
        }
        // Some providers mark every list item as on-screen. Ask for bounds
        // alone first. Never fetch names or previews of rows outside the viewport.
        const int SiblingBudget=192,WindowBudget=768;
        static List<AutomationElement> ListRows(AutomationElement parent,Rect window,System.Windows.Automation.Condition visible,
            CacheRequest metadata,CancellationToken cancel,Scene view) {
            var positions=new CacheRequest {TreeScope=TreeScope.Element,TreeFilter=Automation.ControlViewCondition};
            positions.Add(AutomationElement.BoundingRectangleProperty);
            AutomationElementCollection children;
            using(positions.Activate()) children=parent.FindAll(TreeScope.Children,visible);
            var viewport=Rect.Intersect(parent.Cached.BoundingRectangle,window);
            if(viewport.IsEmpty || viewport.Width<3 || viewport.Height<3) viewport=window;
            var rows=new List<AutomationElement>();
            for(int i=0;i<children.Count;i++) {
                cancel.ThrowIfCancellationRequested();
                if(i>=10000 || rows.Count>=SiblingBudget) {view.Truncated=true;break;}
                var candidate=children[i];
                if(VisibleRow(viewport,candidate.Cached.BoundingRectangle)) rows.Add(candidate.GetUpdatedCache(metadata));
            }
            return rows;
        }
        // Run on a worker thread. Limit inspection to the approved foreground window and visible controls.
        static Scene Capture(DeskApp app,bool visual,Dictionary<string,AutomationElement> map,CancellationToken cancel,bool fallback=false,WindowCapture picture=null) {
            CheckFront(app,cancel);
            var view=new Scene {App=app,Title=Caption(app)};
            if(PrivateField.IsMatch(view.Title)) throw new InvalidDataException("В этом окне могут быть секретные данные.");
            var root=AutomationElement.FromHandle(app.Window);
            var bounds=root.Current.BoundingRectangle;
            if(root.Current.ProcessId!=app.Pid || root.Current.IsPassword || bounds.IsEmpty) throw new InvalidDataException(Stale);
            view.Bounds=bounds;
            var cache=Metadata();
            var stack=new Queue<AutomationElement>();
            stack.Enqueue(root);
            int visited=0;bool sensitive=false;
            var walker=TreeWalker.ControlViewWalker;
            var visible=new AndCondition(Automation.ControlViewCondition,
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(stack.Count>0 && visited<WindowBudget && timer.ElapsedMilliseconds<5500) {
                cancel.ThrowIfCancellationRequested();
                var parent=stack.Dequeue();
                try {
                    string parentKey=parent==root?"":String.Join(".",(int[])parent.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty));
                    List<AutomationElement> rows=parent!=root && parent.Cached.ControlType==ControlType.List?
                        ListRows(parent,bounds,visible,cache,cancel,view):null;
                    int siblings=0;
                    var child=rows==null?walker.GetFirstChild(parent,cache):rows.FirstOrDefault();
                    while(child!=null && visited++<WindowBudget && ++siblings<=SiblingBudget && timer.ElapsedMilliseconds<5500) {
                        cancel.ThrowIfCancellationRequested();
                        if(child.Cached.ProcessId==app.Pid && !child.Cached.IsOffscreen) {
                            if(child.Cached.IsPassword || PrivateField.IsMatch(child.Cached.ClassName+" "+child.Cached.AutomationId)) {
                                sensitive=true;
                            } else {
                                var item=InspectControl(child,root,app,bounds);
                                if(item!=null) {
                                    item.ParentKey=parentKey;
                                    view.Controls.Add(item);
                                    if(map!=null) map[item.Key]=child;
                                }
                                // A selectable row is a complete target. Skip its private preview.
                                if(item==null || !item.Edit && !(item.Selectable && item.DataRow && item.Clickable)) stack.Enqueue(child);
                            }
                        }
                        child=rows==null?walker.GetNextSibling(child,cache):siblings<rows.Count?rows[siblings]:null;
                    }
                    if(child!=null) view.Truncated=true;
                } catch(ElementNotAvailableException) {view.Truncated=true;}
                catch(InvalidOperationException) {view.Truncated=true;}
                catch(COMException) {view.Truncated=true;}
            }
            if(sensitive) throw new InvalidDataException("На экране есть защищённое поле. Продолжи вручную.");
            view.Truncated|=stack.Count>0;
            CheckFront(app,cancel);
            if(visual || fallback && !view.Controls.Any(c=>c.Enabled && (c.Edit || c.Record || c.InvokableButton))) {
                if(view.Truncated) throw new InvalidDataException("Окно слишком сложное для проверки снимка.");
                if(picture!=null) picture.Check(view);
                AddScreenLabels(view,cancel,picture);
                view.Visual=true;
            }
            if(view.Title!=Caption(app)) throw new InvalidDataException(Stale);
            CheckFront(app,cancel);
            return view;
        }
        static bool SameField(AutomationElement el) {
            var focused=AutomationElement.FocusedElement;
            return focused!=null && Automation.Compare(el,focused) && el.Current.HasKeyboardFocus &&
                el.Current.IsEnabled && !el.Current.IsOffscreen && !el.Current.IsPassword;
        }
        static void NoModifiers() {
            foreach(int key in new[]{1,2,13,16,17,18,91,92})
                if(GetAsyncKeyState(key)<0) throw new InvalidDataException("Отпусти кнопки мыши и клавиатуры и повтори просьбу.");
        }
        static void WriteField(DeskAction action,AutomationElement el,CancellationToken cancel) {
            var app=action.View.App;
            if(!el.Current.HasKeyboardFocus) {
                if(String.IsNullOrEmpty(action.Item.Name)) throw new InvalidDataException(Stale);
                el.SetFocus();
            }
            for(int i=0;i<12 && !SameField(el);i++) if(cancel.WaitHandle.WaitOne(35)) cancel.ThrowIfCancellationRequested();
            string current;
            if(!SameField(el) || !InputField(el,out current) || current!=action.Item.Value ||
                action.Op==Operation.Type && current.Length!=0 || action.Op==Operation.Enter && (current.Length==0 || current.Length>900))
                throw new InvalidDataException(Stale);
            var keys=new List<Input>();
            if(action.Op==Operation.Type) {
                string text=action.Argument;
                if(String.IsNullOrWhiteSpace(text) || text.Length>900 || Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\u2028\u2029]"))
                    throw new InvalidDataException("Недопустимый текст.");
                foreach(char ch in text) {
                    keys.Add(new Input {Type=1,Scan=ch,Flags=4});
                    keys.Add(new Input {Type=1,Scan=ch,Flags=6});
                }
            } else {
                keys.Add(new Input {Type=1,Key=13});keys.Add(new Input {Type=1,Key=13,Flags=2});
            }
            if(!SameField(el) || Caption(app)!=action.View.Title) throw new InvalidDataException(Stale);
            CheckFront(app,cancel);
            NoModifiers();
            if(SendInput((uint)keys.Count,keys.ToArray(),40)!=keys.Count)
                throw new InvalidDataException("Неясный результат ввода. Проверь окно.");
        }
        [StructLayout(LayoutKind.Sequential)] struct CursorPoint {public int X,Y;}
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(CursorPoint point);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint point);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
        static void Click(DeskAction action,AutomationElement el,CancellationToken cancel) {
            object p;
            var app=action.View.App;
            if(action.Item.Activates) {
                // In a list, Select often changes only the highlight. Invoke
                // performs the row's default action. Never try both.
                if(el==null || !el.TryGetCurrentPattern(InvokePattern.Pattern,out p)) throw new InvalidDataException(Stale);
                CheckFront(app,cancel);
                ((InvokePattern)p).Invoke();
                return;
            }
            if(action.Item.Selectable) {
                if(el==null || !el.TryGetCurrentPattern(SelectionItemPattern.Pattern,out p)) throw new InvalidDataException(Stale);
                CheckFront(app,cancel);
                ((SelectionItemPattern)p).Select();
                return;
            }
            if(el!=null && el.TryGetCurrentPattern(InvokePattern.Pattern,out p)) {
                CheckFront(app,cancel);
                ((InvokePattern)p).Invoke();
                return;
            }
            if(action.Item.InvokableButton) throw new InvalidDataException(Stale);
            if(el!=null && el.TryGetCurrentPattern(SelectionItemPattern.Pattern,out p)) {
                CheckFront(app,cancel);
                ((SelectionItemPattern)p).Select();
                return;
            }
            Rect box=action.Item.Box;
            var point=new CursorPoint {X=(int)(box.X+box.Width/2),Y=(int)(box.Y+box.Height/2)};
            CheckFront(app,cancel);
            NoModifiers();
            if(GetAncestor(WindowFromPoint(point),2)!=app.Window || !SetCursorPos(point.X,point.Y)) throw new InvalidDataException(Stale);
            if(cancel.WaitHandle.WaitOne(100)) cancel.ThrowIfCancellationRequested();
            CursorPoint now;
            if(!GetCursorPos(out now) || now.X!=point.X || now.Y!=point.Y || GetAncestor(WindowFromPoint(now),2)!=app.Window ||
                Caption(app)!=action.View.Title) throw new InvalidDataException(Stale);
            if(el!=null && el.Current.BoundingRectangle!=box) throw new InvalidDataException(Stale);
            CheckFront(app,cancel);NoModifiers();
            if(SendInput(2,new[]{new Input {Type=0,MouseFlags=2},new Input {Type=0,MouseFlags=4}},40)!=2)
                throw new InvalidDataException("Проверь результат на экране.");
        }
        public static ControlView Validate(DeskAction pending,Scene fresh) {
            if(pending==null || pending.Item==null || fresh.App!=pending.View.App || fresh.Context!=pending.View.Context ||
                fresh.Bounds!=pending.View.Bounds || fresh.Visual!=pending.View.Visual) throw new InvalidDataException(Stale);
            var current=fresh.Controls.Where(c=>c.Signature==pending.Item.Signature && c.Enabled).ToArray();
            if(current.Length!=1 || current[0].Edit!=pending.Item.Edit || current[0].Clickable!=pending.Item.Clickable ||
                current[0].Scroll!=pending.Item.Scroll || current[0].Visual!=pending.Item.Visual ||
                current[0].Selectable!=pending.Item.Selectable || current[0].DataRow!=pending.Item.DataRow ||
                current[0].Document!=pending.Item.Document || current[0].Activates!=pending.Item.Activates ||
                current[0].InvokableButton!=pending.Item.InvokableButton || current[0].Tab!=pending.Item.Tab ||
                current[0].ParentKey!=pending.Item.ParentKey) throw new InvalidDataException(Stale);
            return current[0];
        }
        public static void Act(DeskAction action,bool approved,string goal,CancellationToken cancel,WindowPermit permit=null) {
            cancel.ThrowIfCancellationRequested();
            if(action.Review(goal,permit) && !approved) throw new InvalidOperationException("Approval required.");
            if(action.Op==Operation.Open) {StartSelected(action.App,cancel);return;}
            if(action.Item==null) throw new InvalidDataException(Stale);
            if(permit!=null) permit.CheckStep(action,goal);
            if(!Restore(action.View.App,cancel)) throw new InvalidDataException(Stale);
            var map=new Dictionary<string,AutomationElement>();
            Scene fresh;
            if(action.FromPicture) {
                // The user may leave the review open while the target changes.
                // Recheck the approved pixels locally, without another prediction.
                if(action.Op!=Operation.Click || action.ReviewedSpot==null) throw new InvalidDataException(Stale);
                using(var final=ApprovedPicture(action.View,permit,goal,VisionModel.Key,cancel,map)) {
                    if(!action.ReviewedSpot.Matches(final.Picture)) throw new InvalidDataException(Stale);
                    fresh=final.Picture.View;
                }
            } else fresh=Capture(action.View.App,action.View.Visual,map,cancel);
            var item=Validate(action,fresh);
            if(action.FromPicture && (!action.ReviewedSpot.Hits(item) || !PictureRequest.VerifiedButton(permit,fresh,item,goal)))
                throw new InvalidDataException(Stale);
            var verified=new DeskAction {Op=action.Op,Item=item,View=fresh,Argument=action.Argument,FromPicture=action.FromPicture};
            if(!approved && verified.Review(goal,permit)) throw new InvalidDataException(Stale);
            if(permit!=null) permit.CheckStep(verified,goal);
            var el=item.Visual?null:map[item.Key];
            CheckFront(fresh.App,cancel);NoModifiers();
            if(action.Op==Operation.Click && item.Clickable) {Click(action,el,cancel);return;}
            if((action.Op==Operation.Type || action.Op==Operation.Enter) && item.Edit && el!=null) {WriteField(action,el,cancel);return;}
            object scroll;
            if((action.Op==Operation.Down || action.Op==Operation.Up) && el!=null && item.Scroll &&
                el.TryGetCurrentPattern(ScrollPattern.Pattern,out scroll)) {
                CheckFront(fresh.App,cancel);
                ((ScrollPattern)scroll).Scroll(ScrollAmount.NoAmount,action.Op==Operation.Up?ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement);
                return;
            }
            throw new InvalidDataException(Stale);
        }
    }
}
