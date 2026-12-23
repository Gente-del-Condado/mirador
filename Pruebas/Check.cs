using System;
using System.Threading;
class Check {
 static void Main(){
 var ct=new CancellationTokenSource(23000);
 var l=Obs.Fuentes(24455,"prueba",ct.Token).GetAwaiter().GetResult();
 if(l.Count!=1 || l[0]!="Micrófono/Aux")throw new Exception("fuentes");
 string[] esperado={"V off off","V on off","V on on","V paused on","V on on",
     "V on reconnecting","V on on","V off on","V off off","R off off","V off off",
     "? unknown unknown","R paused on","R paused on"};
 int i=0;
 string error=null;
 try{
     Obs.Vigilar(24455,"prueba",l[0],(m,s,r,d)=>{
         string actual=(m==null?"?":m.Value?"R":"V")+" "+r+" "+d;
         Console.WriteLine(actual);
         if(actual!=esperado[i])error=actual+" en lugar de "+esperado[i];
         if(++i==esperado.Length || error!=null)ct.Cancel();
     },ct.Token).GetAwaiter().GetResult();
 }catch(OperationCanceledException){}
 if(error!=null || i!=esperado.Length)throw new Exception(error??"Tiempo agotado");
 Console.WriteLine("OK");
 }}
