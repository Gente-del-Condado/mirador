using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Collections.Generic;

class ImagenesChat:HttpMessageHandler {
    readonly TaskCompletionSource<bool> listo=new TaskCompletionSource<bool>();
    public int externas;
    public bool filtrado;
    public bool falloTemporal;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        if(req.RequestUri.Host=="api.twitch.tv")return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        if(req.Headers.Authorization!=null || req.Headers.Contains("Client-Id"))filtrado=true;
        Interlocked.Increment(ref externas);
        await listo.Task.ConfigureAwait(false);
        var canal=req.RequestUri.Query=="?id=42";
        if(canal&&falloTemporal){
            falloTemporal=false;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }
        string raw=canal?@"[{""set_id"":""subscriber"",""versions"":[{""id"":""12"",""image_url_2x"":""https://static-cdn.jtvnw.net/badges/v1/973f6fec-ce47-4d47-9582-ece75f3c7296/2""}]}]":"[]";
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(raw)};
    }
    static void Check(bool ok){if(!ok)throw new Exception("Error en el chat");}
    public static void Probar(){
        foreach(string sesion in new[]{"","cliente\ntoken\nrefresh"}){
            var mock=new ImagenesChat();
            var t=new Twitch(sesion,s=>{},mock);
            var cat=new Proveedores(CancellationToken.None);
            var cambios=new List<string>();
            var listo=new ManualResetEventSlim();
            Mensaje ultimo=null;
            var recibir=Chat.ConInsignias(t,(a,m)=>{
                cambios.Add(a+" "+m.Id);
                if(a=="mensaje")m.Catalogos=cat;
                ultimo=m;
                if(a=="actualizar")listo.Set();
            },CancellationToken.None);
            Chat.Procesar("@room-id=42;id=1;badges=moderator/1,subscriber/12;emotes=25:0-4 :a!a PRIVMSG #prueba :Kappa LUL","prueba",recibir);
            Check(ultimo.Iconos.Length==2 && Emotes.Partes(ultimo)[0].id=="25");
            var hora=ultimo.Hora;
            Chat.Procesar("@room-id=42;id=2;badges=vip/1 :b!b PRIVMSG #prueba :hola","prueba",recibir);
            Chat.Procesar("@target-msg-id=2 :tmi.twitch.tv CLEARMSG #prueba :hola","prueba",recibir);
            mock.listo.SetResult(true);
            Check(listo.Wait(3000) && !mock.filtrado && mock.externas==2);
            Check(ultimo.Hora==hora && ultimo.Iconos[1]=="badge:973f6fec-ce47-4d47-9582-ece75f3c7296");
            cat.Importar(6,Encoding.UTF8.GetBytes(@"[{""emoteList"":[{""code"":""LUL"",""id"":""425618""}]}]"));
            recibir("catalogos",null);
            Check(Emotes.Partes(ultimo)[2].id=="425618");
            Check(string.Join(",",cambios)=="mensaje 1,mensaje 2,quitar 2,actualizar 1,actualizar 1");
        }
        var fallo=new ImagenesChat{falloTemporal=true};
        fallo.listo.SetResult(true);
        var mapa=new Twitch("",s=>{},fallo).Insignias("42",CancellationToken.None).GetAwaiter().GetResult();
        Check(fallo.externas==3 && mapa.ContainsKey("subscriber/12"));
        Console.WriteLine("OK chat con carga tardía, insignias, emotes y moderación");
    }
}
