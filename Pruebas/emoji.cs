using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
class Emo:HttpMessageHandler {
    const string badge="3267646d-33f0-4b17-b3df-f923a41db1d0";
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        bool global=req.RequestUri.AbsolutePath.EndsWith("/global");
        if(!global && req.RequestUri.Query!="?broadcaster_id=42")throw new Exception("sala");
        string raw=@"{""data"":[{""set_id"":"""+(global?"moderator":"subscriber")+@""",""versions"":[{""id"":""1"",""image_url_2x"":""https://static-cdn.jtvnw.net/badges/v1/"+badge+@"/2""}]}]}";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(raw)});
    }
    static void Main(){
        var cache=new CacheChat(id=>Task.FromResult(new byte[]{1}));
        var visibles=new System.Collections.Generic.HashSet<string>();
        for(int i=0;i<320;i++)cache.Pedir(i.ToString(),(id,b)=>{if(b==null)visibles.Remove(id);else visibles.Add(id);}).Wait();
        if(visibles.Count!=256||visibles.Contains("0")||!visibles.Contains("319"))throw new Exception("caché");
        var t=new Twitch("cliente\ntoken\nrefresh",s=>{},new Emo());
        var catalogo=t.Insignias("42",CancellationToken.None).Result;
        if(!catalogo.ContainsKey("moderator/1")||!catalogo.ContainsKey("subscriber/1"))throw new Exception("insignias");
        Mensaje m=null;
        var recibir=Chat.ConInsignias(t,(accion,msg)=>m=msg,CancellationToken.None);
        string linea="@badges=moderator/1,subscriber/1;badge-info=subscriber/12;subscriber=1;mod=1;room-id=42;emotes=25:2-6,9-13/42:15-19 :test!a PRIVMSG #prueba :😺 Kappa, Kappa Texto Kappa";
        Chat.Procesar(linea,"prueba",recibir);
        Chat.Procesar(linea,"prueba",recibir);
        if(m.Roles!="[MOD] [SUB 12m] "||m.Iconos.Length!=1)throw new Exception(m.Roles);
        var p=Emotes.Partes(m);
        if(p.Count!=7||p[1].id!="25"||p[2].texto!=", "||p[3].id!="25"||p[5].id!="42"||p[6].texto!=" Kappa"||p[6].id!=null)throw new Exception("rangos");
        Chat.Procesar("@mod=1;subscriber=1 :test!aaa PRIVMSG #prueba :Hola","prueba",recibir);
        if(m.Roles!="[MOD] [SUB] ")throw new Exception("flags");
        Chat.Procesar("@badges=vip/1,founder/0 :test!aaa PRIVMSG #prueba :Hola","prueba",recibir);
        if(m.Roles!="[VIP] [FUND] ")throw new Exception("VIP");
        Chat.Procesar(":test!aaa PRIVMSG #prueba :Hola","prueba",recibir);
        if(m.Roles!="")throw new Exception("sin roles");
        Console.WriteLine("OK roles, catálogo y rangos Unicode. PNG de Twitch en bytes "+Emotes.Descargar("25").Result.Length+" y "+Emotes.Descargar("badge:"+badge).Result.Length);
    }
}
