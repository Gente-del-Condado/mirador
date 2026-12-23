using System;
class Emo {
 static void Main(){
 var d=Emotes.Codigos(new Mensaje{Emotes="25:2-6,8-12/42:14-18",Texto="😺 Kappa Kappa Texto"});
 if(d["Kappa"]!="25"||d["Texto"]!="42")throw new Exception();
 Console.WriteLine(Emotes.Descargar("25").Result.Length);
 }}
