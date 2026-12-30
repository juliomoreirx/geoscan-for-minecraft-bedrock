using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;

static class InputTests {
 [DllImport("user32")] static extern int GetKeyboardLayoutList(int count,IntPtr[] list);
 [DllImport("user32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int ToUnicodeEx(uint vk,uint sc,byte[] keys,[Out] StringBuilder b,int n,uint flags,IntPtr layout);
 [DllImport("user32")] static extern uint MapVirtualKeyEx(uint key,uint type,IntPtr layout);
 [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32")] static extern int GetWindowLong(IntPtr hwnd,int index);
 public static void Run(){
  var layouts=new IntPtr[32];
  int count=GetKeyboardLayoutList(layouts.Length,layouts);
  bool found=false;
  using(var f=(Radar)Activator.CreateInstance(typeof(Radar),BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{Process.GetCurrentProcess(),10,10,0,true,true},null)){
   var h=f.Handle;
   if(!RegisterHotKey(h,150,3,67))throw new Exception("AltGr+C unavailable");
   UnregisterHotKey(h,150);
   for(int i=0;i<count;i++){
    var l=layouts[i];
    if((l.ToInt64()&65535)!=0x416)continue;
    var keys=new byte[256];keys[17]=keys[18]=keys[162]=keys[165]=128;
    var buf=new StringBuilder(12);
    int n=ToUnicodeEx(67,MapVirtualKeyEx(67,0,l),keys,buf,12,4,l);
    Console.WriteLine("Layout "+l.ToString("X")+" AltGr+C "+n+" "+buf);
    if(n==1&&buf.ToString()=="₢")found=true;
   }
   if(!found)Console.WriteLine("SKIP ABNT2 unavailable");
   var hud=new MicroHud();
   f.ShowTarget(hud);hud.Snapshot("build/micro-lost.png");
   string sample="player,1,20,4|angles,0,0|sections,30,decoded,10,confirmed,5|loot_ready|minecraft:diamond_ore,4,18,4,3.50,dy,-2";
   foreach(var extra in new[]{"","|warden,1,20,14"}){
    var rows=new System.Collections.Generic.List<string[]>();
    foreach(string row in (sample+extra).Split('|'))rows.Add(row.Split(','));
    f.Sample(rows);f.ShowTarget(hud);
    hud.Snapshot(extra==""?"build/micro.png":"build/micro-warden.png");
   }
   var hwnd=new System.Windows.Interop.WindowInteropHelper(hud).EnsureHandle();
   if((GetWindowLong(hwnd,-20)&0x08000020)!=0x08000020)throw new Exception("HUD mouse or focus");
   hud.Close();
  }
 }
 public static void Render(Form form,string module){
  foreach(int dpi in new[]{96,144}){
   float scale=dpi/96f;
   using(var b=new Bitmap((int)(form.ClientSize.Width*scale),(int)(form.ClientSize.Height*scale))){
    b.SetResolution(dpi,dpi);
    using(var g=Graphics.FromImage(b)){
     g.Clear(form.BackColor);g.ScaleTransform(scale,scale);
     var e=new PaintEventArgs(g,form.ClientRectangle);
     form.GetType().GetMethod("OnPaint",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{e});
    }
    b.Save("build/"+module+dpi+".png");
   }
  }
 }
}
