using System.Diagnostics;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Net;
using System.Collections;
using Microsoft.Win32;
using System.Net.Http;
class Test{
 [DllImport("advapi32.dll")]static extern int RegOverridePredefKey(IntPtr key,IntPtr replacement);
 static IntPtr hk=new IntPtr(unchecked((int)0x80000001));
 static RegistryKey root;
 static string src=AppDomain.CurrentDomain.BaseDirectory,key="Software\\MiradorTest"+Guid.NewGuid().ToString("N");
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object field(object o,string n){return o.GetType().GetField(n,flags).GetValue(o);}
 static string informe;
 static void log(string s){
    Console.WriteLine(s);
    if(informe!=null)File.AppendAllText(informe,s+Environment.NewLine);
 }
 static byte[] Picture(object overlay){
    using(var ms=new MemoryStream()){
        ((System.Drawing.Bitmap)field(overlay,"compuesto")).Save(ms,System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }
 }
 static async Task Bench(Assembly a){
  var ver=a.GetName().Version.ToString();
  var app=a.GetType("Mirador");
  using(var owner=(Form)Activator.CreateInstance(app))
  using(var overlay=(Form)Activator.CreateInstance(app.GetNestedType("PantallaChat",BindingFlags.NonPublic),new object[]{owner}))
  using(var process=Process.GetCurrentProcess()){
   var type=overlay.GetType();
   var msg=a.GetType("Mensaje");
   Func<int,bool,object> row=(i,gif)=>{
     var x=Activator.CreateInstance(msg);
     msg.GetField("Id").SetValue(x,i.ToString());
     msg.GetField("Autor").SetValue(x,"Chat"+i);
     msg.GetField("Texto").SetValue(x,gif?"Hola mundo GIF GIF GIF":"Hola mundo");
     msg.GetField("Color").SetValue(x,"#42eecc");
     msg.GetField("Roles").SetValue(x,"[MOD] ");
     int id=100+i*3;
     if(gif)msg.GetField("Emotes").SetValue(x,id+":11-13/"+(id+1)+":15-17/"+(id+2)+":19-21");
     return x;
   };
   overlay.Size=new System.Drawing.Size(630,550);overlay.Show();
   var list=(IList)field(overlay,"mensajes");
   var draw=type.GetMethod("Dibujar",flags);
   var receive=type.GetMethod("Recibir",flags);
   var data=File.ReadAllBytes(src+"gif.dat");
   await Task.Delay(350);
   var start=process.TotalProcessorTime;
   await Task.Delay(3000);
   log("BENCH "+ver+" idle_ms3s "+(process.TotalProcessorTime-start).TotalMilliseconds);
   for(int i=0;i<30;i++)type.GetMethod("ActualizarImagen",flags).Invoke(overlay,new object[]{(100+i).ToString(),data});
   for(int i=0;i<10;i++)list.Add(row(i,true));
   draw.Invoke(overlay,null);
   await Task.Delay(350);
   var icon=((IDictionary)field(overlay,"iconos"))["100"];
   var timer=(System.Windows.Forms.Timer)field(overlay,"timer");
   int count=0,last=(int)field(icon,"paso");
   timer.Tick+=(o,e)=>{var next=(int)field(icon,"paso");if(last!=next){last=next;count++;}};
   var n=((IEnumerable)field(overlay,"visibles")).Cast<object>().Count();
   var sw=new Stopwatch();
   // Dos pasadas con la misma mezcla de texto y GIF. La segunda mide en caliente.
   for(int serie=0;serie<2;serie++){
   count=0;sw.Restart();
   start=process.TotalProcessorTime;
   await Task.Delay(5000);
   log("BENCH "+ver+" GIF "+n+" ms "+sw.ElapsedMilliseconds+" CPU_ms "+(process.TotalProcessorTime-start).TotalMilliseconds+" frame_changes "+count);
   }
   if(type.GetField("compuesto",flags)!=null){
    var before=Picture(overlay);
    await Task.Delay(350);
    if(before.SequenceEqual(Picture(overlay))||before.Length<5000)throw new Exception("DIB");
    log("OK fotogramas distintos en la superficie "+before.Length);
    var componer=type.GetMethod("Componer",flags);
    if(componer!=null){
      var paso=icon.GetType().GetField("paso",flags);
      for(int k=0;k<6;k++){
        paso.SetValue(icon,k%2);
        componer.Invoke(overlay,new object[]{false});
        var parcial=Picture(overlay);
        componer.Invoke(overlay,new object[]{true});
        if(!parcial.SequenceEqual(Picture(overlay)))throw new Exception("Diferencia entre repintado parcial y completo");
      }
      log("OK seis comparaciones de imagen parcial y completa");
    }
    for(int k=0;k<50;k++){
     overlay.Width=600+k;draw.Invoke(overlay,null);
    }
    overlay.Width=630;log("OK 50 cambios de ancho");
   }
   list.Clear();draw.Invoke(overlay,null);
   if(type.GetField("ciclos",flags)!=null && ((IDictionary)field(overlay,"ciclos")).Count!=0)
     throw new Exception("Quedan GIF invisibles en memoria");
   overlay.Hide();await Task.Delay(150);
   if(timer.Enabled)throw new Exception("Temporizador activo con el chat oculto");
   overlay.Show();await Task.Delay(150);
   log("OK pausa y limpieza");
   for(int round=0;round<3;round++){
    var items=Enumerable.Range(0,10000).Select(i=>row(i,false)).ToArray();
    sw.Restart();start=process.TotalProcessorTime;
    foreach(var item in items)receive.Invoke(overlay,new object[]{"mensaje",item});
    draw.Invoke(overlay,null);
    log("BENCH "+ver+" burst_ms "+sw.ElapsedMilliseconds+" CPU_ms "+(process.TotalProcessorTime-start).TotalMilliseconds+" retained "+list.Count);
    if(list.Count!=100)throw new Exception("burst");
    await Task.Delay(150);
   }
   overlay.Close();
   log("OK cierre "+ver);
   ((NotifyIcon)field(owner,"tray")).Dispose();
   if(n!=30||count==0)throw new Exception("fotogramas");
  }
 }
 [STAThread] static void Main(string[] args){
  if(args.Contains("--informe")){
   informe=Path.Combine(src,"RESULT.TXT");
   using(File.Open(informe,FileMode.CreateNew,FileAccess.Write)){}
   log("INICIO Mirador");
  }
  Application.EnableVisualStyles();
  using(var window=new Form{Text="Mirador · Prueba de rendimiento"}){
   window.Shown+=async (sender,e)=>{
    try{
     root=Registry.CurrentUser.CreateSubKey(key);
     if(RegOverridePredefKey(hk,root.Handle.DangerousGetHandle())!=0)throw new Exception("Registro");
     using(var k=root.CreateSubKey(@"Software\MiradorTwitch")){
      k.SetValue("Canal","twitch");k.SetValue("ChatW",660);k.SetValue("ChatH",330);
      k.SetValue("ChatPx",26);k.SetValue("ChatFondo",75);k.SetValue("ChatTiempo",0);
     }
     var a=Assembly.LoadFrom(src+"Mirador.exe");
     if(!args.Contains("--individual")){
       var anterior=Assembly.LoadFile(src+"Anterior.exe");
       if(anterior==a)throw new InvalidOperationException("El entorno unificó ambos ejecutables. Usa --individual en dos carpetas separadas.");
       await Bench(anterior);
     }
     await Bench(a);
     log("TODO OK");
    }catch(Exception error){log("ERROR "+error);Environment.ExitCode=1;}
    finally{
     RegOverridePredefKey(hk,IntPtr.Zero);
     if(root!=null){root.Dispose();Registry.CurrentUser.DeleteSubKeyTree(key,false);}
     log("FIN");window.Close();
    }
   };
   Application.Run(window);
  }
 }
}
