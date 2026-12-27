using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

// OBS WebSocket 5.x. Solo lectura, una solicitud pendiente por conexión.
sealed class Obs : IDisposable {
    readonly ClientWebSocket ws=new ClientWebSocket();
    readonly byte[] buffer=new byte[8192];
    int serial;
    const int Inputs=8, Outputs=64;
    bool? mute;
    string rec="unknown",live="unknown";
    Action<bool?,string,string,string> informar;

    public static readonly string[] Campos={"escena","tiemporec","tiempolive","tasa","perdidos","avisoaudio","avisorec"};
    string[] campos=new string[0];
    Action<string> detalle;
    long anteriores=-1;
    readonly System.Diagnostics.Stopwatch reloj=System.Diagnostics.Stopwatch.StartNew();
    long muestra;
    DateTime avisoHasta;
    bool deteniendo;
    string info="";
    bool Ver(string k){return Array.IndexOf(campos,k)>=0;}
    string ultimoAviso;
    void Avisos(){
        if(detalle==null)return;
        var lista=new List<string>();
        if(Ver("avisoaudio")&&live=="on"&&mute==true)lista.Add("MIC SILENCIADO");
        if(Ver("avisorec")&&avisoHasta>DateTime.UtcNow)lista.Add("GRABACIÓN INTERRUMPIDA");
        if(live=="reconnecting")lista.Add("RECONECTANDO");
        if(info!="")lista.Add(info);
        string nuevo=string.Join("   ·   ",lista);
        if(nuevo!=ultimoAviso){detalle(nuevo);ultimoAviso=nuevo;}
    }
    void Grabacion(XElement datos){
        string antes=rec;
        rec=Salida(datos,true);
        if(rec=="changing")deteniendo=(string)datos.Element("outputState")=="OBS_WEBSOCKET_OUTPUT_STOPPING";
        if(rec=="off"){
            if(antes=="on"||antes=="paused")info="";
            if((!deteniendo&&(antes=="on"||antes=="paused"))||!string.IsNullOrEmpty((string)datos.Element("outputError")))
                avisoHasta=DateTime.UtcNow.AddSeconds(12);
            deteniendo=false;
        }else if(rec=="on"){deteniendo=false;avisoHasta=DateTime.MinValue;}
    }
    static string Duracion(XElement datos){
        long ms=(long?)datos.Element("outputDuration")??0;
        return string.Format("{0:00}:{1:00}:{2:00}",ms/3600000,ms/60000%60,ms/1000%60);
    }
    async Task Resumen(XElement grabacion,XElement emision,string nombre,CancellationToken ct){
        var items=new List<string>();
        if(Ver("escena")){
            var actual=await Pedir("GetCurrentProgramScene",nombre,ct);
            string titulo=actual==null?null:(string)actual.Element("currentProgramSceneName");
            if(!string.IsNullOrEmpty(titulo))items.Add(titulo.Substring(0,Math.Min(40,titulo.Length)).Replace("\n"," ").Replace("\r"," "));
        }
        if(Ver("tiemporec")&&grabacion!=null&&(rec=="on"||rec=="paused"))items.Add("REC "+Duracion(grabacion));
        if(emision!=null&&live=="on"){
            if(Ver("tiempolive"))items.Add("LIVE "+Duracion(emision));
            long bytes=(long?)emision.Element("outputBytes")??-1,ahora=reloj.ElapsedMilliseconds;
            if(Ver("tasa")&&anteriores>=0&&bytes>=anteriores&&ahora>muestra)
                items.Add(Math.Round((bytes-anteriores)*8.0/(ahora-muestra))+" kb/s");
            muestra=ahora;anteriores=bytes;
            var saltos=(long?)emision.Element("outputSkippedFrames");
            if(Ver("perdidos")&&saltos.HasValue)items.Add(saltos.Value+" omitidos");
        }else anteriores=-1;
        info=string.Join("   ·   ",items);
    }

    void Notificar(){
        Avisos();
        informar(mute,mute==null?"Fuente no disponible":mute.Value?"Silenciado":"Sin silenciar",rec,live);
    }
    static string Salida(XElement datos,bool grabacion){
        if(datos==null)return "unknown";
        switch((string)datos.Element("outputState")){
            case "OBS_WEBSOCKET_OUTPUT_PAUSED":return "paused";
            case "OBS_WEBSOCKET_OUTPUT_RECONNECTING":return "reconnecting";
            case "OBS_WEBSOCKET_OUTPUT_STARTING":
            case "OBS_WEBSOCKET_OUTPUT_STOPPING":return "changing";
        }
        if(!grabacion && (bool?)datos.Element("outputReconnecting")==true)return "reconnecting";
        bool? activa=(bool?)datos.Element("outputActive");
        if(activa==null)return "unknown";
        if(!activa.Value)return "off";
        if(grabacion && (bool?)datos.Element("outputPaused")==true)return "paused";
        return "on";
    }
    static string Hash(string s){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
    }
    static string Json(string s){
        using(var m=new MemoryStream()){
            new DataContractJsonSerializer(typeof(string)).WriteObject(m,s);
            return Encoding.UTF8.GetString(m.ToArray());
        }
    }
    public void Dispose(){ws.Dispose();}
    async Task Enviar(string texto,CancellationToken ct){
        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(texto)),WebSocketMessageType.Text,true,ct);
    }
    async Task<XElement> Leer(CancellationToken ct){
        using(var m=new MemoryStream()){
            while(true){
                var r=await ws.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
                if(r.MessageType==WebSocketMessageType.Close){
                    if((int?)r.CloseStatus==4009)throw new InvalidDataException("OBS rechazó la contraseña.");
                    throw new IOException();
                }
                if(r.MessageType!=WebSocketMessageType.Text || m.Length+r.Count>4194304)throw new IOException();
                m.Write(buffer,0,r.Count);
                if(r.EndOfMessage)break;
            }
            using(var reader=JsonReaderWriterFactory.CreateJsonReader(m.ToArray(),XmlDictionaryReaderQuotas.Max))
                return XElement.Load(reader,LoadOptions.PreserveWhitespace);
        }
    }
    async Task Abrir(int puerto,string clave,bool eventos,CancellationToken ct){
        using(var limite=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            limite.CancelAfter(6000);
            ws.Options.Proxy=null;
            ws.Options.AddSubProtocol("obswebsocket.json");
            await ws.ConnectAsync(new Uri("ws://127.0.0.1:"+puerto+"/"),limite.Token);
            var hola=await Leer(limite.Token);
            if((int)hola.Element("op")!=0)throw new InvalidDataException("Se necesita OBS WebSocket 5.");
            var auth=hola.Element("d").Element("authentication");
            string extra="";
            if(auth!=null){
                if(clave=="")throw new InvalidDataException("Introduce la contraseña de OBS.");
                var secreto=Hash(clave+(string)auth.Element("salt"));
                extra=",\"authentication\":"+Json(Hash(secreto+(string)auth.Element("challenge")));
            }
            await Enviar("{\"op\":1,\"d\":{\"rpcVersion\":1,\"eventSubscriptions\":"+(eventos?(Inputs|Outputs):0)+extra+"}}",limite.Token);
            if((int)(await Leer(limite.Token)).Element("op")!=2)throw new IOException();
        }
    }
    async Task<XElement> Pedir(string tipo,string nombre,CancellationToken ct,Task<XElement> pendiente=null){
        using(var limite=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            using(var cancelar=limite.Token.Register(ws.Abort)){
            limite.CancelAfter(5000);
            var id=(++serial).ToString();
            string datos=tipo!="GetInputMute"?"{}":"{\"inputName\":"+Json(nombre)+"}";
            await Enviar("{\"op\":6,\"d\":{\"requestType\":\""+tipo+"\",\"requestId\":\""+id+"\",\"requestData\":"+datos+"}}",limite.Token);
            while(true){
                var msg=await (pendiente??Leer(limite.Token));
                pendiente=null;
                if(informar!=null)Evento(msg,nombre);
                var d=msg.Element("d");
                if((int)msg.Element("op")!=7 || (string)d.Element("requestId")!=id)continue;
                return (bool)d.Element("requestStatus").Element("result")?d.Element("responseData"):null;
            }
            }
        }
    }
    void Evento(XElement msg,string nombre){
        if((int)msg.Element("op")!=5)return;
        var d=msg.Element("d");var datos=d.Element("eventData");
        if(datos==null)return;
        string tipo=(string)d.Element("eventType");
        if(tipo=="RecordStateChanged")Grabacion(datos);
        else if(tipo=="StreamStateChanged"){live=Salida(datos,false);if(live!="on")info="";}
        else if(tipo=="InputNameChanged" && (string)datos.Element("oldInputName")==nombre)mute=null;
        else if((string)datos.Element("inputName")!=nombre)return;
        else if(tipo=="InputMuteStateChanged")mute=(bool?)datos.Element("inputMuted");
        else if(tipo=="InputRemoved")mute=null;
        else return;
        Notificar();
    }
    // Medición puntual. El tiempo de conexión y autenticación queda fuera.
    public static async Task<string> Diagnostico(int puerto,string clave){
        string disco="no disponible",latencia="desactivado";
        try{
            var ruta=DiscoImagenes.Ruta();
            long bytes=0;
            if(Directory.Exists(ruta))
                foreach(var f in new DirectoryInfo(ruta).EnumerateFiles("*.img"))bytes+=f.Length;
            disco=(bytes/1048576.0).ToString("F1")+" MiB";
        }catch(IOException){}catch(UnauthorizedAccessException){}
        if(puerto>0){
            latencia="sin respuesta";
            try{
                using(var limite=new CancellationTokenSource(4500))
                using(var obs=new Obs()){
                    await obs.Abrir(puerto,clave,false,limite.Token);
                    var t=System.Diagnostics.Stopwatch.StartNew();
                    if(await obs.Pedir("GetVersion",null,limite.Token)!=null)
                        latencia=t.Elapsed.TotalMilliseconds.ToString("F1")+" ms";
                }
            }catch(Exception){}
        }
        return "Caché en disco · "+disco+"   OBS · "+latencia;
    }

    public static async Task<List<string>> Fuentes(int puerto,string clave,CancellationToken ct){
        using(var obs=new Obs()){
            await obs.Abrir(puerto,clave,false,ct);
            var lista=await obs.Pedir("GetInputList",null,ct);
            var audio=new List<string>();
            foreach(var input in lista.Element("inputs").Elements()){
                string nombre=(string)input.Element("inputName");
                if(nombre!=null && await obs.Pedir("GetInputMute",nombre,ct)!=null)audio.Add(nombre);
            }
            return audio;
        }
    }
    public static async Task Vigilar(int puerto,string clave,string nombre,Action<bool?,string,string,string> informar,CancellationToken ct,string extras="",Action<string> detalle=null){
        while(!ct.IsCancellationRequested){
            try{
                using(var obs=new Obs()){
                    await obs.Abrir(puerto,clave,true,ct);
                    obs.informar=informar;
                    if(!string.IsNullOrEmpty(extras)){obs.campos=extras.Split(',');obs.detalle=detalle;}
                    Task<XElement> lectura=null;
                    while(!ct.IsCancellationRequested){
                        var respuesta=await obs.Pedir("GetInputMute",nombre,ct,lectura);
                        obs.mute=respuesta==null?null:(bool?)respuesta.Element("inputMuted");
                        var grabacion=await obs.Pedir("GetRecordStatus",nombre,ct);
                        obs.Grabacion(grabacion);
                        var emision=await obs.Pedir("GetStreamStatus",nombre,ct);
                        obs.live=Salida(emision,false);
                        if(obs.detalle!=null)await obs.Resumen(grabacion,emision,nombre,ct);
                        obs.Notificar();
                        // Mantener una única lectura activa y comprobar periódicamente la conexión.
                        var pausa=Task.Delay(obs.detalle==null?10000:2000,ct);
                        lectura=obs.Leer(ct);
                        while(await Task.WhenAny(pausa,lectura)==lectura){
                            obs.Evento(await lectura,nombre);
                            lectura=obs.Leer(ct);
                        }
                        ct.ThrowIfCancellationRequested();
                    }
                }
            }catch(InvalidDataException ex){informar(null,ex.Message,"unknown","unknown");}
             catch(Exception){if(!ct.IsCancellationRequested)informar(null,"OBS desconectado. Reintentando…","unknown","unknown");}
            await Task.Delay(4000,ct);
        }
    }
}
