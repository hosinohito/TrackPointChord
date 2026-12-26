using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Setup {
 const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string Pref=@"Software\LENOVO\osdopt";
 const string Name="HoshinoTrackPointChord";
 const string ScrollName="aHScrollutility";
 const string ScrollPath=@"C:\Program Files (x86)\LENOVO\ThinkPad Compact Keyboard with TrackPoint driver\HScrollFun.exe";
 static string Dir=AppDomain.CurrentDomain.BaseDirectory;
 static string App=Path.Combine(Dir,"TrackPointChord.exe");
 static readonly RegistryView[] Views={RegistryView.Registry64,RegistryView.Registry32};
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 static bool Silent;
 static bool IsAdmin(){using(var id=WindowsIdentity.GetCurrent()){return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);}}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Present(string p){return File.Exists(p);}
 static string ScrollValue(RegistryView view){using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))using(var key=hive.OpenSubKey(Run,false)){return key==null?null:key.GetValue(ScrollName,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;}}
 static void VerifyScrollValues(){foreach(var v in Views){string s=ScrollValue(v);if(s!=null&&!Same(s,ScrollPath))throw new InvalidOperationException("Unexpected "+ScrollName+" value in "+v+"; no change.");}}
 static void Scroll(bool restore){
  VerifyScrollValues();
  if(restore&&!Present(ScrollPath))throw new FileNotFoundException("Lenovo HScrollFun.exe was not found; cannot restore an absent executable.",ScrollPath);
  if(!restore){foreach(var p in Process.GetProcessesByName("HScrollFun")){using(p){string file=p.MainModule.FileName;if(!Same(file,ScrollPath))throw new InvalidOperationException("Unexpected HScrollFun process path: "+file);p.Kill();p.WaitForExit(3000);}}}
  foreach(var v in Views){using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,v))using(var key=hive.OpenSubKey(Run,true)){if(key==null)throw new InvalidOperationException("Run key not found.");if(restore)key.SetValue(ScrollName,ScrollPath,RegistryValueKind.String);else key.DeleteValue(ScrollName,false);}}
  foreach(var v in Views){string actual=ScrollValue(v);if(restore?!Same(actual,ScrollPath):actual!=null)throw new InvalidOperationException("Verification failed in "+v);}
 }
 static void SetPreferred(int value){using(var key=Registry.CurrentUser.CreateSubKey(Pref)){key.SetValue("PreferredScroll",value,RegistryValueKind.DWord);if(Convert.ToInt32(key.GetValue("PreferredScroll"))!=value)throw new InvalidOperationException("Preferred Scrolling verification failed.");}}
 static int RunAdmin(string exe,bool silent){var info=new ProcessStartInfo(exe,silent?"--silent":""){UseShellExecute=true,Verb="runas",WorkingDirectory=Dir};using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}}
 static void RunOther(string exe){string p=Path.Combine(Dir,exe);if(!Present(p))throw new FileNotFoundException("Required setup component absent.",p);if(RunAdmin(p,true)!=0)throw new InvalidOperationException("Lenovo configuration step did not complete (cancelled or error).");}
 static bool ButtonsHeld(){return (GetAsyncKeyState(1)&0x8000)!=0||(GetAsyncKeyState(2)&0x8000)!=0||(GetAsyncKeyState(4)&0x8000)!=0;}
 static void StopRemapper(){foreach(var p in Process.GetProcessesByName("TrackPointChord")){using(p){if(!Same(p.MainModule.FileName,App))throw new InvalidOperationException("A different TrackPointChord is running; exit it before uninstall.");for(int i=0;i<25&&ButtonsHeld();i++)Thread.Sleep(100);if(ButtonsHeld())throw new InvalidOperationException("Release all mouse buttons and rerun uninstall.");p.Kill();if(!p.WaitForExit(3000))throw new InvalidOperationException("Remapper did not exit.");}}}
 static string AppCommand(){return "\""+App+"\"";}
 static void ValidateRun(){using(var key=Registry.CurrentUser.OpenSubKey(Run,false)){var v=key==null?null:key.GetValue(Name,null) as string;if(v!=null&&!Same(v,AppCommand()))throw new InvalidOperationException("An existing startup registration uses another directory. Uninstall it first.");}}
 static void SetRun(bool enabled){using(var key=Registry.CurrentUser.CreateSubKey(Run)){if(enabled)key.SetValue(Name,AppCommand(),RegistryValueKind.String);else key.DeleteValue(Name,false);var v=key.GetValue(Name,null) as string;if(enabled?!Same(v,AppCommand()):v!=null)throw new InvalidOperationException("User startup verification failed.");}}
 static void Install(){if(!Present(App))throw new FileNotFoundException("TrackPointChord.exe must stay in this folder.",App);ValidateRun();RunOther("Disable-LenovoScroll.exe");SetPreferred(1);SetRun(true);
  if(!IsAdmin()&&Process.GetProcessesByName("TrackPointChord").Length==0)Process.Start(new ProcessStartInfo(App){UseShellExecute=false,WorkingDirectory=Dir});
  Tell("Installed. TrackPointChord starts at your next sign-in. Keep this folder. Preferred Scrolling must be ON; if a newly connected keyboard is still in compatibility mode, apply that checkbox in Lenovo mouse properties or reconnect.");
 }
 static void Uninstall(){ValidateRun();StopRemapper();SetRun(false);RunOther("Restore-LenovoScroll.exe");SetPreferred(0);Tell("Remapping removed and Lenovo startup restored. Preferred Scrolling is OFF. Sign out/in or reconnect the keyboard to reload Lenovo settings. The installer files remain available.");}
 static void Tell(string s){if(!Silent)MessageBox.Show(s,"TrackPoint Chord",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 static int Check(){bool disabled=true;foreach(var v in Views)disabled &= ScrollValue(v)==null;using(var key=Registry.CurrentUser.OpenSubKey(Run,false))using(var pref=Registry.CurrentUser.OpenSubKey(Pref,false)){return Present(App)&&disabled&&key!=null&&Same(key.GetValue(Name,null) as string,AppCommand())&&pref!=null&&Convert.ToInt32(pref.GetValue("PreferredScroll",0))==1?0:21;}}
 [STAThread] static int Main(string[] args){
  Silent=Array.IndexOf(args,"--silent")>=0;bool check=Array.IndexOf(args,"--check")>=0;if(check)return Check();
  string mode=Path.GetFileNameWithoutExtension(Application.ExecutablePath);
  try{
   if(Same(mode,"Disable-LenovoScroll")||Same(mode,"Restore-LenovoScroll")){
    if(!IsAdmin())return RunAdmin(Application.ExecutablePath,Silent);
    bool restore=Same(mode,"Restore-LenovoScroll");Scroll(restore);
    Tell(restore?"Lenovo scroll startup restored. It resumes at next sign-in. If TrackPointChord remains enabled, uninstall it to avoid double scrolling.":"Lenovo HScrollFun stopped and its two startup entries disabled. Other Lenovo drivers and services were not changed.");
   }else if(Same(mode,"Install"))Install();
   else if(Same(mode,"Uninstall"))Uninstall();
   else throw new InvalidOperationException("Use Install.exe, Uninstall.exe, Disable-LenovoScroll.exe, or Restore-LenovoScroll.exe.");
   return 0;
  }catch(Exception e){MessageBox.Show(e.Message,"TrackPoint Chord setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
 }
}