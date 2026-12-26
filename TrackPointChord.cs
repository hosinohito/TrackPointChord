using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics; using System.Drawing; using System.Threading;

public sealed class MotionSegment {
 int tx,ty,sx,sy,ix,iy;long start,duration;
 public bool Pending {get{return sx!=tx||sy!=ty;}}
 static int Immediate(int v){return v==0?0:Math.Sign(v)*Math.Max(1,Math.Abs(v)/3);}
 public void Begin(int x,int y,long now,long span,out int dx,out int dy){tx=x;ty=y;start=now;duration=Math.Max(1,span);ix=dx=Immediate(x);iy=dy=Immediate(y);sx=dx;sy=dy;}
 public void Advance(long now,out int dx,out int dy){long e=Math.Min(duration,Math.Max(0,now-start));int nx=ix+(int)((tx-ix)*e/duration),ny=iy+(int)((ty-iy)*e/duration);dx=nx-sx;dy=ny-sy;sx=nx;sy=ny;}
 public void Flush(out int dx,out int dy){dx=tx-sx;dy=ty-sy;sx=tx;sy=ty;}
 public static bool SelfTest(){for(int x=-762;x<=762;x+=13)for(int y=-762;y<=762;y+=19){var m=new MotionSegment();int dx,dy,sx=0,sy=0;m.Begin(x,y,100,20,out dx,out dy);if((x!=0&&dx==0)||(y!=0&&dy==0))return false;sx+=dx;sy+=dy;for(int t=102;t<=120;t+=2){m.Advance(t,out dx,out dy);if((x!=0&&dx!=0&&Math.Sign(dx)!=Math.Sign(x))||(y!=0&&dy!=0&&Math.Sign(dy)!=Math.Sign(y)))return false;sx+=dx;sy+=dy;}m.Flush(out dx,out dy);if(dx!=0||dy!=0||sx!=x||sy!=y||m.Pending)return false;m.Begin(x,y,200,20,out dx,out dy);sx=dx;sy=dy;m.Advance(205,out dx,out dy);sx+=dx;sy+=dy;m.Flush(out dx,out dy);if(sx+dx!=x||sy+dy!=y||m.Pending)return false;}return true;}
}
public sealed class ChordButtons {
 public const long WindowMs=250;
 public int Held {get;private set;}
 public int Forwarded {get;private set;}
 public bool Active {get;private set;}
 long firstAt;
 static int Down(int b){return b==1?0x201:0x204;}
 static int Up(int b){return b==1?0x202:0x205;}
 public bool Input(int msg,long at,Action<int> emit){
  int b=(msg==0x201||msg==0x202)?1:2;bool down=msg==0x201||msg==0x204;
  if(down){
   if((Held&b)!=0)return false;
   int prior=Held;Held|=b;
   if(Active)return false;
   if(prior!=0&&Held==3&&at>=firstAt&&at-firstAt<=WindowMs){
    if((Forwarded&1)!=0)emit(Up(1));if((Forwarded&2)!=0)emit(Up(2));
    Forwarded=0;Active=true;return true;
   }
   if(prior==0)firstAt=at;
   emit(Down(b));Forwarded|=b;
  }else{
   if((Held&b)==0)return false;
   Held&=~b;
   if(Active){if(Held==0)Active=false;return false;}
   if((Forwarded&b)!=0){emit(Up(b));Forwarded&=~b;}
   if(Held!=0)firstAt=long.MinValue/2;
  }
  return false;
 }
 public void Reset(Action<int> emit){if((Forwarded&1)!=0)emit(Up(1));if((Forwarded&2)!=0)emit(Up(2));Held=Forwarded=0;Active=false;firstAt=0;}
 public static bool SelfTest(){
  foreach(int a in new[]{1,2}){int b=3-a;
   foreach(int delay in new[]{0,1,70,120,249,250,251,1000}){
    foreach(bool reverse in new[]{false,true}){
     var c=new ChordButtons();var e=new List<int>();long t=3000;
     if(c.Input(Down(a),t,e.Add)||e.Count!=1||e[0]!=Down(a)||c.Held!=a||c.Forwarded!=a||c.Active)return false;
     bool expected=delay<=WindowMs;
     if(c.Input(Down(b),t+delay,e.Add)!=expected||c.Active!=expected||c.Held!=3)return false;
     if(expected){if(e.Count!=2||e[1]!=Up(a)||c.Forwarded!=0)return false;}
     else{if(e.Count!=2||e[1]!=Down(b)||c.Forwarded!=3)return false;}
     c.Input(Up(reverse?b:a),t+delay+1,e.Add);
     if(c.Active!=expected)return false;
     c.Input(Up(reverse?a:b),t+delay+2,e.Add);
     if(c.Active||c.Held!=0||c.Forwarded!=0||e.Count!=(expected?2:4))return false;
     if(!expected&&(e[2]!=Up(reverse?b:a)||e[3]!=Up(reverse?a:b)))return false;
    }
   }
   var s=new ChordButtons();var o=new List<int>();
   s.Input(Down(a),0,o.Add);s.Input(Up(a),1,o.Add);
   if(s.Input(Down(b),2,o.Add)||s.Active||o.Count!=3||o[2]!=Down(b))return false;
   s.Reset(o.Add);if(o.Count!=4||o[3]!=Up(b)||s.Held!=0)return false;
   s.Input(Down(a),10,o.Add);s.Input(Down(b),20,o.Add);s.Input(Up(a),30,o.Add);int count=o.Count;
   s.Input(Down(a),40,o.Add);s.Input(Up(b),50,o.Add);s.Input(Up(a),60,o.Add);
   if(o.Count!=count||s.Active||s.Held!=0)return false;
   s.Input(Down(a),100,o.Add);count=o.Count;s.Input(Down(a),110,o.Add);
   if(o.Count!=count)return false;s.Reset(o.Add);if(o.Count!=count+1||o[o.Count-1]!=Up(a))return false;
  }
  return true;
 }
}
public class TrackPointChord:NativeWindow, IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct RID {public ushort page,use; public uint flags;public IntPtr hwnd;}
 [StructLayout(LayoutKind.Sequential)] struct Header {public uint type,size;public IntPtr dev,wparam;}
 [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT {public int dx,dy;public uint mouseData,flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] struct INPUT {public uint type; public MOUSEINPUT mi;}
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(RID[] list,uint count,uint size);
 [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input,uint cmd,IntPtr data,ref uint size,uint hs);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr dev,uint cmd,StringBuilder data,ref uint size);
 [DllImport("user32.dll",EntryPoint="GetRawInputDeviceInfoW")] static extern uint Info(IntPtr dev,uint cmd,IntPtr data,ref uint size);
 [DllImport("hid.dll")] static extern int HidP_GetUsages(int typ,ushort page,ushort link,[Out] ushort[] list,ref uint count,IntPtr prep,byte[] report,uint reportLength);
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n, INPUT[] input,int size);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Hook callback,IntPtr module,uint thread);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int n,IntPtr w,IntPtr l);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid); [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid); [DllImport("advapi32.dll")]static extern bool OpenProcessToken(IntPtr p,uint access,out IntPtr token); [DllImport("advapi32.dll")]static extern bool GetTokenInformation(IntPtr token,int cls,out int value,int len,out int returned); [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h); delegate IntPtr Hook(int n,IntPtr w,IntPtr l);
 readonly Dictionary<IntPtr,int> kinds=new Dictionary<IntPtr,int>();
 readonly Dictionary<IntPtr,IntPtr> pp=new Dictionary<IntPtr,IntPtr>();
 readonly Stopwatch watch=Stopwatch.StartNew();
 readonly ApplicationContext context=new ApplicationContext(); readonly NotifyIcon tray=new NotifyIcon(){Icon=SystemIcons.Application,Text="TrackPoint Chord",Visible=false};
 
  readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer(){Interval=10};
 readonly MotionSegment motion=new MotionSegment();System.Threading.Timer motionTimer;IntPtr motionHwnd;int motionPosted;long lastMotionTick;bool highRes;
 const int MotionMessage=0x8041;
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 [DllImport("winmm.dll")]static extern uint timeBeginPeriod(uint ms);
 [DllImport("winmm.dll")]static extern uint timeEndPeriod(uint ms);
 void MotionEvent(int x,int y){FinishMotion(false);long now=watch.ElapsedTicks;long gap=lastMotionTick==0?Stopwatch.Frequency*10/1000:now-lastMotionTick;lastMotionTick=now;long span=Math.Min(Stopwatch.Frequency*22/1000,Math.Max(Stopwatch.Frequency*6/1000,gap));int dx,dy;motion.Begin(6*x,6*y,now,span,out dx,out dy);EmitFine(dx,dy);if(motion.Pending)motionTimer.Change(1,2);}
 void EmitFine(int dx,int dy){if(dx!=0||dy!=0)Emit(0x2001,dx,dy);}
 void FinishMotion(bool release){if(motionTimer!=null)motionTimer.Change(Timeout.Infinite,Timeout.Infinite);int dx,dy;motion.Flush(out dx,out dy);if(syntheticMiddle)EmitFine(dx,dy);if(release){lastMotionTick=0;if(highRes){timeEndPeriod(1);highRes=false;}}}
 void AdvanceMotion(){int dx,dy;motion.Advance(watch.ElapsedTicks,out dx,out dy);if(syntheticMiddle)EmitFine(dx,dy);if(!motion.Pending)motionTimer.Change(Timeout.Infinite,Timeout.Infinite);}
 readonly List<ButtonEvent> pending=new List<ButtonEvent>();
 readonly List<RawEvent> raw=new List<RawEvent>();
 class ButtonEvent{public int msg;public long t;}
 class RawEvent{public int msg;public long t;public bool target;}
 bool middle,syntheticMiddle,closed,lastMouseWasTarget,enabled=true;int passthroughHeld;readonly ChordButtons buttons=new ChordButtons();int held{get{return buttons.Held;}}bool chord{get{return buttons.Active;}}long lastTarget;int wheelX,wheelY;
 int middleDown,middleUp,middleMove,chordCount,chordMove,matchedTarget,matchedOther,fallback,originalMiddleWheel,sendFail;
 Hook hookProc;IntPtr hook;
 static readonly UIntPtr marker=new UIntPtr(0x54504348);
 int Kind(IntPtr dev){int k;if(kinds.TryGetValue(dev,out k))return k;uint n=0;GetRawInputDeviceInfo(dev,0x20000007,null,ref n);if(n==0||n>2048)return 0;var name=new StringBuilder((int)n);if(GetRawInputDeviceInfo(dev,0x20000007,name,ref n)==uint.MaxValue)return 0;string s=name.ToString().ToUpperInvariant();k=0;if(s.Contains("17EF")&&s.Contains("6048")){if(s.Contains("COL02"))k=1;else if(s.Contains("COL07"))k=2;else if(s.Contains("COL08"))k=3;}kinds[dev]=k;return k;}
 IntPtr Prep(IntPtr dev){IntPtr p;if(pp.TryGetValue(dev,out p))return p;uint n=0;Info(dev,0x20000005,IntPtr.Zero,ref n);if(n==0||n>8192)return IntPtr.Zero;p=Marshal.AllocHGlobal((int)n);if(Info(dev,0x20000005,p,ref n)==uint.MaxValue){Marshal.FreeHGlobal(p);return IntPtr.Zero;}pp[dev]=p;return p;}
 bool Emit(uint flags,int x=0,int y=0,int data=0){var i=new INPUT{type=0,mi=new MOUSEINPUT{flags=flags,dx=x,dy=y,mouseData=unchecked((uint)data),extra=marker}};if(SendInput(1,new[]{i},Marshal.SizeOf(typeof(INPUT)))!=1){sendFail++;return false;}return true;}
 static uint Flags(int msg){switch(msg){case 0x201:return 2;case 0x202:return 4;case 0x204:return 8;case 0x205:return 16;default:return 0;}}
 void Forward(int msg){uint f=Flags(msg);if(f!=0)Emit(f);}
 void TargetButton(int msg,long at){
  bool was=chord;
  if(buttons.Input(msg,at,Forward)){chordCount++;wheelX=wheelY=0;}
  else if(was&&!chord)wheelX=wheelY=0;
 }
 void Match(){long now=watch.ElapsedMilliseconds;
  for(int j=0;j<pending.Count;){var a=pending[j];int i=raw.FindIndex(q=>q.msg==a.msg&&Math.Abs(q.t-a.t)<=45);
   if(i>=0){var b=raw[i];raw.RemoveAt(i);pending.RemoveAt(j);if(b.target){matchedTarget++;TargetButton(a.msg,a.t);}else{matchedOther++;Forward(a.msg);}}
   else if(now-a.t>=35){pending.RemoveAt(j);fallback++;Forward(a.msg);}else j++;
  }
  raw.RemoveAll(q=>now-q.t>45);
 }
 IntPtr cachedFg;bool cachedAllowed; long checkedAt; bool ForegroundAllowed(){IntPtr fg=GetForegroundWindow();long now=watch.ElapsedMilliseconds;if(fg==cachedFg&&now-checkedAt<500)return cachedAllowed;cachedFg=fg;checkedAt=now;cachedAllowed=false;if(fg==IntPtr.Zero)return false;uint id;GetWindowThreadProcessId(fg,out id);IntPtr p=OpenProcess(0x1000,false,id);if(p==IntPtr.Zero)return false;try{IntPtr token;if(!OpenProcessToken(p,8,out token))return false;try{int v,n;if(GetTokenInformation(token,20,out v,4,out n))cachedAllowed=v==0;}finally{CloseHandle(token);}}finally{CloseHandle(p);}return cachedAllowed;} IntPtr HookFn(int n,IntPtr w,IntPtr l){
  if(n>=0&&!closed){int msg=(int)w;int flags=Marshal.ReadInt32(l,12);
   if((flags&1)==0 && Flags(msg)!=0){int bit=(msg==0x201||msg==0x202)?1:2;bool down=msg==0x201||msg==0x204;if((passthroughHeld&bit)!=0){if(!down)passthroughHeld&=~bit;}else if(enabled&&ForegroundAllowed()&&passthroughHeld==0&&(lastMouseWasTarget||held!=0||pending.Count!=0)){pending.Add(new ButtonEvent{msg=msg,t=watch.ElapsedMilliseconds});return (IntPtr)1;}else if(down){passthroughHeld|=bit;}}
   if((msg==0x207||msg==0x208||msg==0x20a||msg==0x20e)&&middle&&(flags&1)!=0){ // avoid interfering with our own input
    int off=IntPtr.Size==8?24:20;ulong extra=IntPtr.Size==8?unchecked((ulong)Marshal.ReadInt64(l,off)):unchecked((uint)Marshal.ReadInt32(l,off));
    if(extra!=marker.ToUInt64())originalMiddleWheel++;
   }
   if(msg==0x200 && (flags&1)==0 && chord && lastMouseWasTarget && ForegroundAllowed() && watch.ElapsedMilliseconds-lastTarget<120)return (IntPtr)1;
  }
  return CallNextHookEx(hook,n,w,l);
 }
 void RawButton(int msg,bool target){raw.Add(new RawEvent{msg=msg,t=watch.ElapsedMilliseconds,target=target});Match();}
 void Move(int dx,int dy){if(dx==0&&dy==0)return;lastTarget=watch.ElapsedMilliseconds;
  if(chord){chordMove++;wheelX+=dx;wheelY+=dy;while(Math.Abs(wheelX)>=24){int s=Math.Sign(wheelX);Emit(0x1000,data:s*120);wheelX-=24*s;}while(Math.Abs(wheelY)>=24){int s=Math.Sign(wheelY);Emit(0x800,data:-s*120);wheelY-=24*s;}}

 }
 void ResetInput(){FinishMotion(true);if(syntheticMiddle)Emit(0x40);syntheticMiddle=false;middle=false;buttons.Reset(Forward);wheelX=wheelY=0;lastMouseWasTarget=false;raw.Clear();foreach(var a in pending)Forward(a.msg);pending.Clear();} void Middle(bool down){if(down==middle)return;middle=down;if(down){middleDown++;syntheticMiddle=enabled&&ForegroundAllowed()&&Emit(0x20);if(syntheticMiddle&&!highRes)highRes=(timeBeginPeriod(1)==0);}else{middleUp++;FinishMotion(true);if(syntheticMiddle)Emit(0x40);syntheticMiddle=false;}}
 protected override void WndProc(ref Message m){
 if(m.Msg==MotionMessage){Interlocked.Exchange(ref motionPosted,0);if(!closed)AdvanceMotion();return;}if(m.Msg==0xfe&&!closed&&m.WParam.ToInt32()==2&&Kind(m.LParam)>0){ResetInput();kinds.Remove(m.LParam);IntPtr memory;if(pp.TryGetValue(m.LParam,out memory)){Marshal.FreeHGlobal(memory);pp.Remove(m.LParam);}} if(m.Msg==255&&!closed){uint size=0,hs=(uint)Marshal.SizeOf(typeof(Header));GetRawInputData(m.LParam,0x10000003,IntPtr.Zero,ref size,hs);
 if(size>=hs+8&&size<65536){IntPtr b=Marshal.AllocHGlobal((int)size);
 try{if(GetRawInputData(m.LParam,0x10000003,b,ref size,hs)==size){var h=(Header)Marshal.PtrToStructure(b,typeof(Header));int k=Kind(h.dev);IntPtr p=IntPtr.Add(b,(int)hs);
 if(h.type==0&&size>=hs+24){int fl=Marshal.ReadInt16(p,4)&65535;bool target=k==1;if(target){lastTarget=watch.ElapsedMilliseconds;lastMouseWasTarget=true;}else if(h.dev!=IntPtr.Zero){lastMouseWasTarget=false;}if((fl&1)!=0)RawButton(0x201,target);if((fl&2)!=0)RawButton(0x202,target);if((fl&4)!=0)RawButton(0x204,target);if((fl&8)!=0)RawButton(0x205,target);if(target)Move(Marshal.ReadInt32(p,12),Marshal.ReadInt32(p,16));}
 else if(h.type==2&&(k==2||k==3)){int len=Marshal.ReadInt32(p,0),n=Marshal.ReadInt32(p,4);
 if(len>0&&n>0&&((long)len*n)<=size-hs-8){var prep=k==2?Prep(h.dev):IntPtr.Zero;for(int j=0;j<n;j++){byte[] report=new byte[len];Marshal.Copy(IntPtr.Add(p,8+j*len),report,0,len);
 if(k==2&&prep!=IntPtr.Zero){ushort[] list=new ushort[64];uint count=64;if(HidP_GetUsages(0,0xff00,0,list,ref count,prep,report,(uint)len)==0x00110000){bool down=false;for(int z=0;z<count;z++)if(list[z]==0xfb)down=true;Middle(down);}}
 else if(k==3&&middle&&syntheticMiddle&&enabled&&ForegroundAllowed()&&len==3&&report[0]==22){int x=unchecked((sbyte)report[1]),y=-unchecked((sbyte)report[2]);if(x!=0||y!=0){middleMove++;MotionEvent(x,y);}}
 }}}
 }}finally{Marshal.FreeHGlobal(b);}
 }}
 base.WndProc(ref m);
 }
 public TrackPointChord(){var cp=new CreateParams();cp.Parent=(IntPtr)(-3);CreateHandle(cp);motionHwnd=Handle;motionTimer=new System.Threading.Timer(o=>{if(Interlocked.Exchange(ref motionPosted,1)==0&&!PostMessage(motionHwnd,MotionMessage,IntPtr.Zero,IntPtr.Zero))Interlocked.Exchange(ref motionPosted,0);},null,Timeout.Infinite,Timeout.Infinite);var menu=new ContextMenuStrip();var pause=new ToolStripMenuItem("Pause");pause.Click+=(sender,e)=>{enabled=!enabled;ResetInput();pause.Text=enabled?"Pause":"Resume";tray.Text=enabled?"TrackPoint Chord":"TrackPoint Chord (paused)";};menu.Items.Add(pause);menu.Items.Add("Exit",null,(sender,e)=>context.ExitThread());tray.ContextMenuStrip=menu;tray.Visible=true;var x=new[]{new RID{page=1,use=2,flags=0x2100,hwnd=Handle},new RID{page=0xff00,use=1,flags=0x2100,hwnd=Handle},new RID{page=0xff10,use=1,flags=0x2100,hwnd=Handle}};
 if(!RegisterRawInputDevices(x,(uint)x.Length,(uint)Marshal.SizeOf(typeof(RID))))throw new Exception("raw register "+Marshal.GetLastWin32Error());
 hookProc=HookFn;hook=SetWindowsHookEx(14,hookProc,GetModuleHandle(null),0);if(hook==IntPtr.Zero)throw new Exception("mouse hook "+Marshal.GetLastWin32Error());
 timer.Tick+=(sender,e)=>{if(closed)return;Match();};timer.Start();}
 public void Dispose(){if(closed)return;closed=true;timer.Stop();FinishMotion(true);motionTimer.Dispose();tray.Visible=false;tray.Dispose();if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}foreach(var a in pending)Forward(a.msg);pending.Clear();if(syntheticMiddle)Emit(0x40);buttons.Reset(Forward);foreach(var p in pp.Values)Marshal.FreeHGlobal(p);pp.Clear();DestroyHandle();}
 [STAThread] public static void Main(string[] args){if(args.Length==1&&args[0]=="--selftest"){Environment.Exit(MotionSegment.SelfTest()&&ChordButtons.SelfTest()?0:20);return;}bool created;using(var mutex=new Mutex(true,@"Local\HoshinoTrackPointChord",out created)){if(!created)return;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);try{using(var w=new TrackPointChord()){Application.Run(w.context);}}catch(Exception e){MessageBox.Show("TrackPoint Chord could not start: "+e.Message,"TrackPoint Chord");}}}
}