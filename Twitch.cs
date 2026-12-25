using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class Twitch {
    const string Auth="https://id.twitch.tv/oauth2/";
    readonly HttpClient http;
    readonly Action<string> guardar;
    readonly SemaphoreSlim mutex=new SemaphoreSlim(1,1);
    DateTime validar,renovar;
    string id,acceso,refresh;
    public string Cliente {get{return id;}}
    public bool Conectado {get{return !String.IsNullOrEmpty(acceso);}}
    public Twitch(string datos,Action<string> guardar,HttpMessageHandler handler=null) {
        this.guardar=guardar;
        http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mirador/2.0");
        string[] partes=datos.Split('\n');
        if(partes.Length==3){id=partes[0];acceso=partes[1];refresh=partes[2];}
    }
    [DataContract] class OAuth {
        [DataMember] public string device_code {get;set;}
        [DataMember] public string user_code {get;set;}
        [DataMember] public string verification_uri {get;set;}
        [DataMember] public int interval {get;set;}
        [DataMember] public int expires_in {get;set;}
        [DataMember] public string message {get;set;}
        [DataMember] public string access_token {get;set;}
        [DataMember] public string refresh_token {get;set;}
        [DataMember] public string client_id {get;set;}
    }
    [DataContract] class Streams {
        [DataMember(IsRequired=true)] public StreamInfo[] data {get;set;}
    }
    [DataContract] class StreamInfo {
        [DataMember(IsRequired=true)] public int viewer_count {get;set;}
    }
    static T Leer<T>(string raw) {
        using(var s=new MemoryStream(Encoding.UTF8.GetBytes(raw)))
            return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);
    }
    static Exception Error(string texto){return new InvalidOperationException(texto);}
    async Task<OAuth> Enviar(string ruta,Dictionary<string,string> campos,CancellationToken ct) {
        using(var body=new FormUrlEncodedContent(campos))
        using(var r=await http.PostAsync(Auth+ruta,body,ct).ConfigureAwait(false)) {
            if(r.IsSuccessStatusCode || (int)r.StatusCode==400)
                return Leer<OAuth>(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
            throw Error("Twitch OAuth HTTP "+(int)r.StatusCode+". Comprueba el Client ID público.");
        }
    }
    async Task<OAuth> Validar(string cliente,string token,CancellationToken ct){
        using(var req=new HttpRequestMessage(HttpMethod.Get,Auth+"validate")){
            req.Headers.Authorization=new AuthenticationHeaderValue("OAuth",token);
            using(var r=await http.SendAsync(req,ct).ConfigureAwait(false)){
                if((int)r.StatusCode==401)return null;
                if(!r.IsSuccessStatusCode)throw Error("Validación HTTP "+(int)r.StatusCode);
                var info=Leer<OAuth>(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                if(info.client_id!=cliente)throw Error("Client ID incorrecto.");
                return info;
            }
        }
    }
    void Fechas(int segundos){
        validar=DateTime.UtcNow.AddMinutes(55);
        renovar=DateTime.UtcNow.AddSeconds(Math.Max(1,segundos-60));
    }
    void Recordar(string cliente,OAuth datos){
        if(String.IsNullOrEmpty(datos.access_token)||String.IsNullOrEmpty(datos.refresh_token))
            throw Error("Vuelve a conectar Twitch.");
        guardar(cliente+"\n"+datos.access_token+"\n"+datos.refresh_token);
        id=cliente;acceso=datos.access_token;refresh=datos.refresh_token;
        Fechas(datos.expires_in);
    }
    public async Task Conectar(string cliente,Action<Uri,string> abrir,CancellationToken ct){
        var d=await Enviar("device",new Dictionary<string,string>{{"client_id",cliente},{"scopes",""}},ct);
        Uri uri;
        if(!Uri.TryCreate(d.verification_uri,UriKind.Absolute,out uri)||uri.Scheme!="https"||
           (uri.Host!="www.twitch.tv"&&uri.Host!="twitch.tv")||uri.AbsolutePath!="/activate"||
           String.IsNullOrEmpty(d.device_code))throw Error("Comprueba el Client ID y que el cliente sea público.");
        ct.ThrowIfCancellationRequested();
        abrir(uri,d.user_code);
        DateTime fin=DateTime.UtcNow.AddSeconds(d.expires_in);
        int pausa=Math.Max(1,d.interval);
        while(DateTime.UtcNow<fin){
            await Task.Delay(TimeSpan.FromSeconds(pausa),ct);
            var t=await Enviar("token",new Dictionary<string,string>{{"client_id",cliente},{"scopes",""},
                {"device_code",d.device_code},{"grant_type","urn:ietf:params:oauth:grant-type:device_code"}},ct);
            if(t.message=="authorization_pending")continue;
            if(t.message=="slow_down"){pausa+=5;continue;}
            if(String.IsNullOrEmpty(t.access_token))throw Error("Autorización cancelada o caducada.");
            if(await Validar(cliente,t.access_token,ct)==null)throw Error("La sesión de Twitch no es válida.");
            await mutex.WaitAsync(ct);
            try{ct.ThrowIfCancellationRequested();Recordar(cliente,t);}finally{mutex.Release();}
            return;
        }
        throw Error("Código caducado. Pulsa Conectar de nuevo.");
    }
    public async Task Olvidar(){
        await mutex.WaitAsync();
        try{guardar("");id=acceso=refresh=null;}finally{mutex.Release();}
    }
    async Task Renovar(CancellationToken ct){
        // Una renovación consume el token anterior. Guarda el nuevo incluso si cambia el intervalo.
        ct.ThrowIfCancellationRequested();
        var t=await Enviar("token",new Dictionary<string,string>{{"client_id",id},{"grant_type","refresh_token"},
            {"refresh_token",refresh}},CancellationToken.None).ConfigureAwait(false);
        if(String.IsNullOrEmpty(t.access_token)){
            guardar("");id=acceso=refresh=null;throw Error("Sesión caducada. Vuelve a conectar Twitch.");
        }
        Recordar(id,t);
        validar=DateTime.MinValue;
    }
    async Task Preparar(CancellationToken ct){
        if(DateTime.UtcNow>=validar){
            var v=await Validar(id,acceso,ct).ConfigureAwait(false);
            if(v==null){await Renovar(ct).ConfigureAwait(false);return;}
            Fechas(v.expires_in);
        }
        if(DateTime.UtcNow>=renovar)await Renovar(ct).ConfigureAwait(false);
    }
    public async Task Mantener(){
        if(!Conectado || !mutex.Wait(0))return;
        try{if(Conectado)await Preparar(CancellationToken.None).ConfigureAwait(false);}
        catch(Exception){/* Se vuelve a intentar y se informa al consultar. */}
        finally{mutex.Release();}
    }
    [DataContract] class Catalogo {
        [DataMember] public Grupo[] data {get;set;}
    }
    [DataContract] class Grupo {
        [DataMember] public string set_id {get;set;}
        [DataMember] public Insignia[] versions {get;set;}
    }
    [DataContract] class Insignia {
        [DataMember] public string id {get;set;}
        [DataMember] public string image_url_2x {get;set;}
    }
    async Task<Grupo[]> Grupos(string sala,bool global,CancellationToken ct){
        // El respaldo público nunca recibe el token ni el Client ID.
        for(int intento=Conectado?0:1;intento<=2;intento++){
            if(intento==2)await Task.Delay(900,ct).ConfigureAwait(false);
            bool oficial=intento==0;
            string url=oficial?"https://api.twitch.tv/helix/chat/badges"+(global?"/global":"?broadcaster_id="+sala)
                :"https://api.ivr.fi/v2/twitch/badges/"+(global?"global":"channel?id="+sala);
            try{
                using(var req=new HttpRequestMessage(HttpMethod.Get,url)){
                    if(oficial){
                        req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",acceso);
                        req.Headers.Add("Client-Id",id);
                    }
                    using(var r=await http.SendAsync(req,ct).ConfigureAwait(false)){
                        if(!r.IsSuccessStatusCode){
                            // Reintentar una vez los fallos transitorios del respaldo.
                            int codigo=(int)r.StatusCode;
                            if(!oficial && codigo<500 && codigo!=408)break;
                            continue;
                        }
                        var raw=await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var grupos=oficial?Leer<Catalogo>(raw).data:Leer<Grupo[]>(raw);
                        if(grupos!=null)return grupos;
                    }
                }
            }catch(Exception){if(ct.IsCancellationRequested)break;}
        }
        return null;
    }
    public Task<Dictionary<string,string>> Insignias(string sala,CancellationToken ct){
        return CargarInsignias(sala,ct,()=>{});
    }
    public async Task<Dictionary<string,string>> CargarInsignias(string sala,CancellationToken ct,Action incompleto){
        var res=new Dictionary<string,string>();
        if(!System.Text.RegularExpressions.Regex.IsMatch(sala??"","^[0-9]{1,24}$"))return res;
        var listas=await Task.WhenAll(Grupos(sala,true,ct),Grupos(sala,false,ct)).ConfigureAwait(false);
        if(listas[0]==null||listas[1]==null)incompleto();
        foreach(var lista in listas)if(lista!=null)foreach(var grupo in lista){
            if(grupo==null || grupo.versions==null)continue;
            foreach(var v in grupo.versions){
                if(v==null)continue;
                var match=System.Text.RegularExpressions.Regex.Match(v.image_url_2x??"",
                    @"^https://static-cdn\.jtvnw\.net/badges/v1/([0-9a-fA-F-]{36})/2$");
                if(match.Success)res[grupo.set_id+"/"+v.id]="badge:"+match.Groups[1].Value;
            }
        }
        return res;
    }
    public async Task<string> Consultar(string canal,CancellationToken ct){
        await mutex.WaitAsync(ct).ConfigureAwait(false);
        try{
            if(!Conectado)throw Error("Sin sesión");
            await Preparar(ct).ConfigureAwait(false);
            for(int intento=0;intento<2;intento++){
                using(var req=new HttpRequestMessage(HttpMethod.Get,"https://api.twitch.tv/helix/streams?user_login="+Uri.EscapeDataString(canal))){
                    req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",acceso);
                    req.Headers.Add("Client-Id",id);
                    req.Headers.CacheControl=new CacheControlHeaderValue{NoCache=true,NoStore=true};
                    using(var r=await http.SendAsync(req,ct).ConfigureAwait(false)){
                        if((int)r.StatusCode==401 && intento==0){await Renovar(ct).ConfigureAwait(false);continue;}
                        if(!r.IsSuccessStatusCode)throw Error("HTTP "+(int)r.StatusCode);
                        var streams=Leer<Streams>(await r.Content.ReadAsStringAsync().ConfigureAwait(false)).data;
                        if(streams.Length==0)return "—";
                        if(streams[0].viewer_count<0)throw Error("Recuento inválido");
                        return streams[0].viewer_count.ToString();
                    }
                }
            }
            throw Error("Vuelve a conectar Twitch.");
        }finally{mutex.Release();}
    }
}
