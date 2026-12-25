using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using System.Collections.Generic;

class Mensaje {
    public string Respuesta,Autor,Texto,Color,Id,Usuario,Emotes,Roles,Badges,Sala;
    public string[] Iconos=new string[0],RolesIconos=new string[0];
    public Mensaje Copia(){return (Mensaje)MemberwiseClone();}
    public Proveedores Catalogos;
    public DateTime Hora=DateTime.UtcNow;
}
static class Chat {
    static readonly Dictionary<string,string> nombres=new Dictionary<string,string>{
        {"broadcaster","CANAL"},{"moderator","MOD"},{"lead_moderator","MOD+"},{"vip","VIP"},
        {"subscriber","SUB"},{"founder","FUND"},{"partner","VERIF"},{"staff","STAFF"},
        {"admin","ADMIN"},{"global_mod","MOD"},{"premium","PRIME"},{"turbo","TURBO"},
        {"bits","BITS"},{"sub-gifter","REGALO"},{"sub-gift-leader","REGALO"},
        {"artist-badge","ARTE"},{"charity","ONG"},{"bot","BOT"},{"ambassador","AMB"}
    };
    public static string Roles(Dictionary<string,string> tags){
        var roles=new List<string>();
        foreach(var b in Tag(tags,"badges").Split(',')){
            string label;
            if(nombres.TryGetValue(b.Split('/')[0],out label)&&!roles.Contains(label))roles.Add(label);
        }
        if(Tag(tags,"mod")=="1"&&!roles.Contains("MOD")&&!roles.Contains("MOD+"))roles.Insert(0,"MOD");
        if(Tag(tags,"vip")=="1"&&!roles.Contains("VIP"))roles.Add("VIP");
        if(Tag(tags,"subscriber")=="1"&&!roles.Contains("SUB"))roles.Add("SUB");
        if(roles.Contains("SUB"))foreach(var b in Tag(tags,"badge-info").Split(',')){
            int meses;
            if(b.StartsWith("subscriber/")&&int.TryParse(b.Substring(11),out meses)&&meses>0&&meses<1000){
                roles[roles.IndexOf("SUB")]="SUB "+meses+"m";break;
            }
        }
        return roles.Count==0?"":"["+string.Join("] [",roles)+"] ";
    }
    static void Resolver(Mensaje m,Dictionary<string,string> mapa){
        var iconos=new List<string>();
        var roles=new List<string>();
        foreach(var badge in m.Badges.Split(',')){
            string id,rol;
            var tipo=badge.Split('/')[0];
            if(!mapa.TryGetValue(badge,out id)){
                if(tipo!="subscriber" || !mapa.TryGetValue("subscriber/0",out id))continue;
            }
            if(iconos.Contains(id))continue;
            iconos.Add(id);
            roles.Add(nombres.TryGetValue(tipo,out rol)?rol:"");
        }
        m.Iconos=iconos.ToArray();m.RolesIconos=roles.ToArray();
    }
    // El receptor siempre ve primero el mensaje original. Al completar una
    // descarga solo se actualizan filas existentes, sin reiniciar su duración.
    public static Action<string,Mensaje> ConInsignias(Twitch twitch,Action<string,Mensaje> recibir,CancellationToken ct){
        var guardia=new object();
        var recientes=new List<Mensaje>();
        // Insignias de Twitch que no dependen del canal. El catálogo del
        // canal reemplaza la imagen de suscriptor en cuanto esté disponible.
        var mapa=new Dictionary<string,string>{
            {"moderator/1","badge:3267646d-33f0-4b17-b3df-f923a41db1d0"},
            {"lead_moderator/1","badge:0822047b-65e0-46f2-94a9-d1091d685d33"},
            {"subscriber/0","badge:5d9f2208-5dd8-11e7-8513-2ff4adfae661"},
            {"broadcaster/1","badge:5527c58c-fb7d-422d-b71b-f309dcb85cc1"},
            {"founder/0","badge:511b78a9-ab37-472f-9569-457753bbe7d3"},
            {"vip/1","badge:b817aba4-fad8-49e2-b88a-7cc744dfa6ec"},
            {"premium/1","badge:bbbe0db0-a598-423e-86d0-f9fb98ca1933"}
        };
        DateTime reintentar=DateTime.MinValue;
        bool cargando=false;
        return (accion,m)=>{
            lock(guardia){
                if(ct.IsCancellationRequested)return;
                if(accion=="catalogos"){
                    foreach(var previo in recientes)recibir("actualizar",previo);
                    return;
                }
                if(accion=="quitar")recientes.RemoveAll(x=>x.Id==m.Id);
                if(accion=="borrar")recientes.RemoveAll(x=>m.Usuario==""||x.Usuario==m.Usuario);
                if(accion=="mensaje"){
                    if(String.IsNullOrEmpty(m.Id))m.Id=Guid.NewGuid().ToString("N");
                    if(!String.IsNullOrEmpty(m.Badges))Resolver(m,mapa);
                    recientes.Add(m);
                    if(recientes.Count>100)recientes.RemoveAt(0);
                }
                recibir(accion,m);
                if(accion!="mensaje" || String.IsNullOrEmpty(m.Sala) || cargando || DateTime.UtcNow<reintentar)return;
                cargando=true;
                bool completo=true;
                twitch.CargarInsignias(m.Sala,ct,()=>completo=false).ContinueWith(t=>{
                    lock(guardia){
                        cargando=false;
                        if(ct.IsCancellationRequested)return;
                        bool ok=t.Status==TaskStatus.RanToCompletion && t.Result.Count>0;
                        reintentar=DateTime.UtcNow.AddSeconds(ok&&completo?600:30);
                        if(!ok)return;
                        foreach(var item in t.Result)mapa[item.Key]=item.Value;
                        for(int i=0;i<recientes.Count;i++){
                            if(String.IsNullOrEmpty(recientes[i].Badges))continue;
                            var copia=recientes[i].Copia();
                            Resolver(copia,mapa);recientes[i]=copia;
                            recibir("actualizar",copia);
                        }
                    }
                },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            }
        };
    }
    static Task Escribir(ClientWebSocket ws,string linea,CancellationToken ct){
        return ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(linea+"\r\n")),WebSocketMessageType.Text,true,ct);
    }
    static string Tag(Dictionary<string,string> tags,string k){
        string v;return tags.TryGetValue(k,out v)?v:"";
    }
    public static void Procesar(string linea,string canal,Action<string,Mensaje> recibir){
        var tags=new Dictionary<string,string>();
        if(linea.StartsWith("@")){
            int espacio=linea.IndexOf(' ');if(espacio<0)return;
            foreach(string t in linea.Substring(1,espacio-1).Split(';')){
                int i=t.IndexOf('=');if(i>0)tags[t.Substring(0,i)]=t.Substring(i+1);
            }
            linea=linea.Substring(espacio+1);
        }
        string[] partes=linea.Split(new[]{' '},4);
        if(partes.Length<3 || partes[2]!="#"+canal)return;
        if(partes[1]=="ROOMSTATE"||partes[1]=="JOIN"){recibir("Conectado",null);return;}
        if(partes[1]=="CLEARCHAT"){recibir("borrar",new Mensaje{Usuario=Tag(tags,"target-user-id")});return;}
        if(partes[1]=="CLEARMSG"){recibir("quitar",new Mensaje{Id=Tag(tags,"target-msg-id")});return;}
        if(partes[1]!="PRIVMSG" || partes.Length<4 || !partes[3].StartsWith(":"))return;
        string nombre=Tag(tags,"display-name");
        if(nombre=="")nombre=partes[0].TrimStart(':').Split('!')[0];
        string texto=partes[3].Substring(1);
        if(texto.StartsWith("\u0001ACTION "))texto=texto.Substring(8).TrimEnd('\u0001');
        var badges=Tag(tags,"badges");
        if(Tag(tags,"mod")=="1" && !badges.Contains("moderator/"))badges+=",moderator/1";
        if(Tag(tags,"vip")=="1" && !badges.Contains("vip/"))badges+=",vip/1";
        if(Tag(tags,"subscriber")=="1" && !badges.Contains("subscriber/") && !badges.Contains("founder/"))badges+=",subscriber/0";
        recibir("mensaje",new Mensaje{Respuesta=Tag(tags,"reply-parent-display-name"),Roles=Roles(tags),Badges=badges.Trim(','),Sala=Tag(tags,"room-id"),Autor=nombre,Texto=texto,Color=Tag(tags,"color"),Id=Tag(tags,"id"),Usuario=Tag(tags,"user-id"),Emotes=Tag(tags,"emotes")});
    }
    public static async Task Escuchar(string canal,Action<string,Mensaje> recibir,CancellationToken ct){
        if(Canal.Nombre(canal)!=canal||canal=="")return;
        int espera=3;
        while(!ct.IsCancellationRequested){
            try{
                recibir("Conectando…",null);
                using(var ws=new ClientWebSocket()){
                    using(var limite=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                        limite.CancelAfter(12000);
                        await ws.ConnectAsync(new Uri("wss://irc-ws.chat.twitch.tv:443/"),limite.Token);
                    }
                    var catalogos=new Proveedores(ct);
                    Action<Task> refrescar=t=>{if(!ct.IsCancellationRequested)recibir("catalogos",null);};
                    Task globales=catalogos.Cargar("").ContinueWith(refrescar,TaskScheduler.Default);
                    Task canalEmotes=null;
                    Action<string,Mensaje> enviar=(a,m)=>{
                        if(m!=null)m.Catalogos=catalogos;
                        recibir(a,m);
                    };
                    await Escribir(ws,"CAP REQ :twitch.tv/tags twitch.tv/commands",ct);
                    await Escribir(ws,"PASS SCHMOOPIIE",ct);
                    await Escribir(ws,"NICK justinfan"+new Random().Next(100000,9999999),ct);
                    await Escribir(ws,"JOIN #"+canal,ct);
                    var bytes=new byte[16384];
                    while(!ct.IsCancellationRequested){
                        using(var m=new MemoryStream())
                        using(var limite=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                            limite.CancelAfter(330000);
                            while(true){
                                var r=await ws.ReceiveAsync(new ArraySegment<byte>(bytes),limite.Token);
                                if(r.MessageType!=WebSocketMessageType.Text || m.Length+r.Count>1048576)throw new IOException();
                                m.Write(bytes,0,r.Count);if(r.EndOfMessage)break;
                            }
                            foreach(var l in Encoding.UTF8.GetString(m.GetBuffer(),0,(int)m.Length).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                                if(l.StartsWith("PING "))await Escribir(ws,"PONG :tmi.twitch.tv",ct);
                                else if(l.StartsWith(":tmi.twitch.tv RECONNECT")||l.StartsWith(":tmi.twitch.tv NOTICE *"))throw new IOException();
                                else{
                                    if(canalEmotes==null && l.StartsWith("@")){
                                        var sala=System.Text.RegularExpressions.Regex.Match(l,@"(?:^@|;)room-id=([0-9]+)(?:;| )");
                                        if(sala.Success){
                                            canalEmotes=catalogos.Cargar(sala.Groups[1].Value).ContinueWith(refrescar,TaskScheduler.Default);
                                        }
                                    }
                                    Procesar(l,canal,enviar);
                                }
                            }
                            espera=3;
                        }
                    }
                }
            }catch(Exception){if(!ct.IsCancellationRequested)recibir("Desconectado. Reintentando…",null);}
            await Task.Delay(espera*1000,ct);espera=Math.Min(60,espera*2);
        }
    }
}
