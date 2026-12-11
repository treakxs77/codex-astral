using System;using System.Linq;using System.Collections.Generic;
namespace Blish_HUD.Input { public class MouseEventArgs:EventArgs{} public static class Input { public static Mouse Mouse=new Mouse(); } public class Mouse { public object ActiveControl; } }
namespace Blish_HUD.Controls {
 using Blish_HUD.Input;
 public class Control {public bool Enabled=true; public ContextMenuStrip Parent;public event EventHandler<MouseEventArgs> Click;public bool Disposed;public void Release(){if(Enabled&&!Disposed)OnClick(new MouseEventArgs());}protected virtual void OnClick(MouseEventArgs e){Click?.Invoke(this,e);}public void Dispose(){Disposed=true;Click=null;Parent=null;} }
 public class ContextMenuStripItem:Control {public bool CanCheck;public bool Checked;public string Text;public ContextMenuStripItem(string text){Text=text;} protected override void OnClick(MouseEventArgs e) {
            // It is important that we handle this first to avoid mistakenly removing
            // the handlers if the control is disposed of during the click.
            base.OnClick(e);

            if (this.CanCheck) {
                this.Checked = !this.Checked;
            } else {
                this.Parent?.Hide();
            }
        } }
 public class ContextMenuStrip {static List<WeakReference<ContextMenuStrip>> _contextMenuStrips=new List<WeakReference<ContextMenuStrip>>();const int CLICK_DEBOUNCE=1;static double _lastOpenTime=0;public bool Visible=true,MouseOver=false;public List<ContextMenuStripItem> Children=new List<ContextMenuStripItem>();public ContextMenuStrip(){_contextMenuStrips.Add(new WeakReference<ContextMenuStrip>(this));}public void AddMenuItem(ContextMenuStripItem item){Children.Add(item);item.Parent=this;}public void Hide(){Visible=false;foreach(var c in Children)c.Dispose();Children.Clear();}public static void Press(){HandleMouseButtonPressed(null,new MouseEventArgs());}private static void HandleMouseButtonPressed(object sender, MouseEventArgs e) {
            // Debounce to prevent mistakenly closing the menu immediatley after opening (or when
            // this event is triggered after the same event that triggered it to open)
            if (GameService.Overlay.CurrentGameTime.TotalGameTime.TotalMilliseconds - _lastOpenTime < CLICK_DEBOUNCE) return;

            lock (_contextMenuStrips) {
                WeakReference<ContextMenuStrip>[] allMenuStrips = _contextMenuStrips.ToArray();

                if (Input.Mouse.ActiveControl is ContextMenuStripItem { CanCheck: true } || Input.Mouse.ActiveControl is ContextMenuStrip) return;

                foreach (var cmsRef in allMenuStrips) {
                    if (!cmsRef.TryGetTarget(out var cms)) {
                        _contextMenuStrips.Remove(cmsRef);
                        continue;
                    }

                    if (!cms.Visible) continue;

                    if (!cms.MouseOver) cms.Hide();
                }
            }
        } }
 public static class GameService {public static Overlay Overlay=new Overlay();} public class Overlay {public GameTime CurrentGameTime=new GameTime();}public class GameTime {public TimeSpan TotalGameTime=TimeSpan.FromSeconds(10);}
 public static class ScreenNotification {public static int Count;public static void ShowNotification(string text){Count++;}}
}
namespace BhModule.Community.Pathing.State {public interface IPackState{} public class TestState:IPackState{public int Calls;public string Target;}}
namespace BhModule.Community.Pathing.Utility {
 using BhModule.Community.Pathing.State;
 public class PathingCategory{public string DisplayName;}
 public class ReplayActionItem{public string Label;public bool Enabled;public Action Execute;}
 public static class ReplayActions{public static IEnumerable<ReplayActionItem> Get(IPackState state,PathingCategory cat){var s=(TestState)state;return new[]{new ReplayActionItem{Label="Refaire",Enabled=true,Execute=()=>{s.Calls++;s.Target=cat.DisplayName;}},new ReplayActionItem{Label="Stop",Enabled=true,Execute=()=>s.Calls++},new ReplayActionItem{Label="Disabled",Enabled=false}};}}
}
class MouseLifecycleTests {
 static int checks;static void Check(bool ok,string m){checks++;if(!ok)throw new Exception(m);}
 static void Run(bool old,int action,string name){var state=new BhModule.Community.Pathing.State.TestState();var cat=new BhModule.Community.Pathing.Utility.PathingCategory{DisplayName=name};var parent=new Blish_HUD.Controls.ContextMenuStrip();var menu=new Blish_HUD.Controls.ContextMenuStrip();int refresh=0;BhModule.Community.Pathing.UI.Controls.ReplayMenu.Populate(menu,state,cat,()=>refresh++);var item=menu.Children[action];if(old)item.CanCheck=false;Blish_HUD.Input.Input.Mouse.ActiveControl=item;Blish_HUD.Controls.ContextMenuStrip.Press();item.Release();if(old){Check(state.Calls==0,"Previous non-checkable entry reproduces lost click");Check(item.Disposed,"Parent closes and disposes entry on mouse-down");}else if(action==2){Check(state.Calls==0&&refresh==0,"Disabled action never executes");menu.Hide();parent.Hide();}else{Check(state.Calls==1&&refresh==1,"Action and refresh execute exactly once");Check(!menu.Visible,"Action closes its menu after capturing click");if(action==0)Check(state.Target==name,"Exact selected family or success passed to action");parent.Hide();}}
 static void Main(){Run(true,0,"family");Run(false,0,"family");Run(false,0,"family.success");Run(false,1,"family");Run(false,2,"family");Console.WriteLine("PASS "+checks+" mouse lifecycle assertions using official Blish 1.2 menu mouse-down and OnClick implementations; rendering not simulated");}
}
