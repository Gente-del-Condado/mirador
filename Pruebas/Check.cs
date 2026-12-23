using System;
using System.Threading;
class Check {
 static void Main(){
 var ct=new CancellationTokenSource(23000);
 var l=Obs.Fuentes(24455,"prueba",ct.Token).GetAwaiter().GetResult();
 if(l.Count!=1 || l[0]!="Micrófono/Aux")throw new Exception("fuentes");
 var estados="";
 try{Obs.Vigilar(24455,"prueba",l[0],(m,s)=>{Console.WriteLine(s);estados+=m==null?"?":m.Value?"R":"V";if(estados.Length==6)ct.Cancel();},ct.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){}
 if(estados!="VRV?RR")throw new Exception(estados);
 Console.WriteLine("OK");
 }}
