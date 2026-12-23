using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using System.Collections.Generic;

class Mensaje {
    public string Autor,Texto,Color,Id,Usuario,Emotes,Roles,Badges,Sala;
    public string[] Iconos=new string[0];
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
    // Un catálogo por conexión. Los mensajes nunca esperan a la red para mostrarse.
    public static Action<string,Mensaje> ConInsignias(Twitch twitch,Action<string,Mensaje> recibir,CancellationToken ct){
        Task<Dictionary<string,string>> carga=null;
        DateTime reintentar=DateTime.MinValue;
        return (accion,m)=>{
            if(accion=="mensaje" && !string.IsNullOrEmpty(m.Badges) && twitch.Conectado){
                if(carga==null || (carga.IsCompleted && DateTime.UtcNow>=reintentar)){
                    carga=twitch.Insignias(m.Sala,ct);
                    reintentar=DateTime.UtcNow.AddMinutes(10);
                }
                if(carga.Status==TaskStatus.RanToCompletion){
                    var ids=new List<string>();
                    foreach(var badge in m.Badges.Split(',')){
                        string id;
                        if(carga.Result.TryGetValue(badge,out id)&&!ids.Contains(id))ids.Add(id);
                    }
                    m.Iconos=ids.ToArray();
                }
            }
            recibir(accion,m);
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
        recibir("mensaje",new Mensaje{Roles=Roles(tags),Badges=Tag(tags,"badges"),Sala=Tag(tags,"room-id"),Autor=nombre,Texto=texto,Color=Tag(tags,"color"),Id=Tag(tags,"id"),Usuario=Tag(tags,"user-id"),Emotes=Tag(tags,"emotes")});
    }
    public static async Task Escuchar(string canal,Action<string,Mensaje> recibir,CancellationToken ct){
        if(Canal.Nombre(canal)!=canal||canal=="")return;
        var catalogos=new Proveedores(ct);
        var globales=catalogos.Cargar("");
        Task canalEmotes=null;
        Action<string,Mensaje> enviar=(a,m)=>{
            if(m!=null)m.Catalogos=catalogos;
            recibir(a,m);
        };
        int espera=3;
        while(!ct.IsCancellationRequested){
            try{
                recibir("Conectando…",null);
                using(var ws=new ClientWebSocket()){
                    using(var limite=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                        limite.CancelAfter(12000);
                        await ws.ConnectAsync(new Uri("wss://irc-ws.chat.twitch.tv:443/"),limite.Token);
                    }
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
                            foreach(var l in Encoding.UTF8.GetString(m.ToArray()).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                                if(l.StartsWith("PING "))await Escribir(ws,"PONG :tmi.twitch.tv",ct);
                                else if(l.StartsWith(":tmi.twitch.tv RECONNECT")||l.StartsWith(":tmi.twitch.tv NOTICE *"))throw new IOException();
                                else{
                                    if(canalEmotes==null && l.StartsWith("@")){
                                        var sala=System.Text.RegularExpressions.Regex.Match(l,@"(?:^@|;)room-id=([0-9]+)(?:;| )");
                                        if(sala.Success){
                                            canalEmotes=catalogos.Cargar(sala.Groups[1].Value);
                                            await Task.WhenAny(Task.WhenAll(globales,canalEmotes),Task.Delay(1200,ct)).ConfigureAwait(false);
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
