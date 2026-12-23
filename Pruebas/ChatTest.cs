using System;
using System.Threading;
class ChatTest {
 static void Main(){
 int n=0;
 Chat.Procesar("@color=#FF2200;display-name=Test;id=a;user-id=b :test!aaa PRIVMSG #prueba :¡Hola! 👋","prueba",(a,m)=>{if(m.Autor!="Test"||m.Texto!="¡Hola! 👋"||m.Color!="#FF2200")throw new Exception();n++;});
 Chat.Procesar("@target-msg-id=a :tmi.twitch.tv CLEARMSG #prueba :mensaje","prueba",(a,m)=>{if(a!="quitar"||m.Id!="a")throw new Exception();n++;});
 Chat.Procesar("@target-user-id=b :tmi.twitch.tv CLEARCHAT #prueba :test","prueba",(a,m)=>{if(a!="borrar"||m.Usuario!="b")throw new Exception();n++;});
 Chat.Procesar(":tmi.twitch.tv CLEARCHAT #prueba","prueba",(a,m)=>{if(a!="borrar"||m.Usuario!="")throw new Exception();n++;});
 Chat.Procesar(":test!aaa PRIVMSG #otro :hola","prueba",(a,m)=>{throw new Exception();});
 if(n!=4)throw new Exception();
 Console.WriteLine("OK parser y moderación");
 var ct=new CancellationTokenSource(22000);
 int recibidos=0;
 try{Chat.Escuchar("elxokas",(a,m)=>{if(a=="mensaje"){if(++recibidos==3)ct.Cancel();}else if(m==null)Console.WriteLine(a);},ct.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){}
 Console.WriteLine("Mensajes reales: "+recibidos);
 }}
