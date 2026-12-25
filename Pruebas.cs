using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
class Pruebas:HttpMessageHandler{
    int n;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        int code=200;
        string raw="";
        string url=req.RequestUri.AbsoluteUri;
        string datos=req.Content==null?"":await req.Content.ReadAsStringAsync();
        switch(n++){
            case 0: Check(url.EndsWith("/device")&&datos.Contains("client_id=cliente"));raw=@"{""device_code"":""d"",""user_code"":""ABC"",""verification_uri"":""https://www.twitch.tv/activate"",""interval"":1,""expires_in"":30}";break;
            case 1: Check(datos.Contains("device_code=d"));code=400;raw=@"{""message"":""authorization_pending""}";break;
            case 2: raw=@"{""access_token"":""t1"",""refresh_token"":""r1"",""expires_in"":14400}";break;
            case 3:case 8:case 10:Check(url.EndsWith("/validate")); raw=@"{""client_id"":""cliente"",""expires_in"":14400}";break;
            case 4: Check(req.Headers.CacheControl.NoCache);Check(url=="https://api.twitch.tv/helix/streams?user_login=prueba"&&req.Headers.Authorization.ToString()=="Bearer t1"&&req.Headers.Contains("Client-Id"));raw=@"{""data"":[{""viewer_count"":12}]}";break;
            case 5:code=401;break;
            case 6:Check(datos.Contains("refresh_token=r1"));raw=@"{""access_token"":""t2"",""refresh_token"":""r2"",""expires_in"":14400}";break;
            case 7: Check(req.Headers.Authorization.ToString()=="Bearer t2");raw=@"{""data"":[{""viewer_count"":9}]}";break;
            case 9:raw=@"{""data"":[{""viewer_count"":0}]}";break;
            case 11:raw=@"{""data"":[]}";break;
            default:throw new Exception("Secuencia incorrecta");
        }
        return new HttpResponseMessage((HttpStatusCode)code){Content=new StringContent(raw)};
    }
    static void Check(bool ok){if(!ok)throw new Exception("Fallo de prueba");}
    static void Main(){
        ImagenesChat.Probar();
        DiscoTest.Probar();
        Versiones.Probar();
        string store="";
        var mock=new Pruebas();
        var t=new Twitch("",s=>store=s,mock);
        var ct=CancellationToken.None;
        t.Conectar("cliente",(u,c)=>Check(c=="ABC"),ct).GetAwaiter().GetResult();
        foreach(string v in new[]{"12","9","0","—"}){
            if(v=="—")t=new Twitch(store,s=>store=s,mock);
            var dato=Canal.Consultar("prueba",ct,t).GetAwaiter().GetResult();
            Console.WriteLine(dato.Item2);Check(dato.Item1==v && dato.Item2.StartsWith("Twitch Helix"));
        }
        Check(store.EndsWith("t2\nr2"));
        t.Olvidar().GetAwaiter().GetResult();Check(!t.Conectado&&store=="");
        Console.WriteLine("OK");
    }
}
