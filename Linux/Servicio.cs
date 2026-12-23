using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

// Únicamente canal local de entrada/salida con la interfaz de Qt.
class Servicio {
    static Twitch twitch;
    static CancellationTokenSource trabajo=new CancellationTokenSource(), login=new CancellationTokenSource();
    static void Emitir(object dato){Console.WriteLine(JsonSerializer.Serialize(dato));}
    static async Task Main(){
        Console.InputEncoding=new UTF8Encoding(false);
        Console.OutputEncoding=new UTF8Encoding(false);
        string linea;
        while((linea=await Console.In.ReadLineAsync())!=null){
            try{
                var a=JsonSerializer.Deserialize<Dictionary<string,string>>(linea);
                switch(a["op"]){
                    case "inicio":
                        twitch=new Twitch(a["sesion"],s=>Emitir(new{op="sesion",s}));
                        break;
                    case "listar":
                        _=Listar(int.Parse(a["puerto"]),a["clave"]);break;
                    case "login":
                        login.Cancel();login=new CancellationTokenSource();
                        _=Login(a["id"],login.Token);break;
                    case "olvidar":
                        login.Cancel();await twitch.Olvidar();break;
                    case "activar":
                        trabajo.Cancel();trabajo=new CancellationTokenSource();
                        Lanzar(a,trabajo.Token);break;
                }
            }catch(Exception){Emitir(new{op="error",s="Revisa los ajustes."});}
        }
        trabajo.Cancel();login.Cancel();
    }
    static async Task Listar(int puerto,string clave){
        using(var fin=new CancellationTokenSource(30000)){
            try{var lista=await Obs.Fuentes(puerto,clave,fin.Token);Emitir(new{op="fuentes",lista});}
            catch(Exception){Emitir(new{op="fuentes",lista=new string[0]});}
        }
    }
    static async Task Login(string cliente,CancellationToken ct){
        try{
            await twitch.Conectar(cliente,(u,c)=>Emitir(new{op="url",url=u.AbsoluteUri,c}),ct);
            Emitir(new{op="conectado"});
        }catch(Exception){if(!ct.IsCancellationRequested)Emitir(new{op="error",s="Twitch no pudo autorizar la sesión. Comprueba el Client ID."});}
    }
    static async Task Icono(string id,CancellationToken ct){
        var bytes=await Emotes.Descargar(id);
        if(bytes!=null&&!ct.IsCancellationRequested)Emitir(new{op="imagen",id,bytes});
    }
    static void Lanzar(Dictionary<string,string> a,CancellationToken ct){
        string canal=Canal.Nombre(a["canal"]);
        if(canal=="")return;
        _=Sondeo.Ejecutar(int.Parse(a["intervalo"])*1000,ct,t=>Canal.Consultar(canal,t,twitch),
            (hora,r)=>{if(!ct.IsCancellationRequested)Emitir(new{op="vista",valor=r.Item1,detalle=r.Item2});});
        _=Task.Run(async()=>{while(!ct.IsCancellationRequested){await Task.Delay(60000,ct);await twitch.Mantener();}},ct);
        if(a["fuente"]!="")_=Obs.Vigilar(int.Parse(a["puerto"]),a["clave"],a["fuente"],
            (mute,estado)=>{if(!ct.IsCancellationRequested)Emitir(new{op="obs",mute,estado});},ct);
        var pedidos=new HashSet<string>();
        if(a["chat"]=="1")_=Chat.Escuchar(canal,(accion,m)=>{
            if(ct.IsCancellationRequested)return;
            var codigos=m==null?null:Emotes.Codigos(m);
            if(codigos!=null)foreach(var id in codigos.Values)
                if(pedidos.Count<256 && pedidos.Add(id))_=Icono(id,ct);
            Emitir(new{op="chat",accion,codigos,nombre=m?.Autor,texto=m?.Texto,color=m?.Color,id=m?.Id,usuario=m?.Usuario});
        },ct);
    }
}
