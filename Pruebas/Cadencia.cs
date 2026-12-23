using System;
using System.Threading;
using System.Diagnostics;
using System.Threading.Tasks;
class Cadencia{
static void Main(){
if(Canal.Nombre("https://twitch.tv/Abc/")!="abc"||Canal.Leer("0","abc")!="0"||Canal.Leer("abc is offline","abc")!="—"||Canal.LeerIvr("[{\"login\":\"abc\",\"stream\":{\"viewersCount\":102}}]","abc")!="102")throw new Exception();
int i=0;
long anterior=0;
var ct=new CancellationTokenSource(20000);
var sw=Stopwatch.StartNew();
Sondeo.Ejecutar(5000,ct.Token,async token=>{
long inicio=sw.ElapsedMilliseconds;
if(i>0 && inicio-anterior<4900)throw new Exception("Demasiado rápido");
anterior=inicio;
Console.WriteLine("Inicio "+inicio);
await Task.Delay(i==1?5500:100,token);
return Tuple.Create(new[]{"1","19","4","0"}[i],"ok");
},(inicio,lectura)=>{Console.WriteLine(lectura.Item1);if(lectura.Item1=="?")throw new Exception();if(++i==4)ct.Cancel();}).GetAwaiter().GetResult();
if(i!=4)throw new Exception();
Console.WriteLine("OK");
}}
