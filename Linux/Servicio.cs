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
                    case "version":
                        _=Comprobar(a["descargar"]=="1");break;
                    case "medir":
                        _=Task.Run(async()=>Emitir(new{op="medicion",texto=await Obs.Diagnostico(int.Parse(a["puerto"]),a["clave"])}));
                        break;
                    case "limpiar":
                        Emitir(new{op="resultado",texto=Emotes.Limpiar()+" imágenes borradas del disco."});break;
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
                        Lanzar(a);break;
                }
            }catch(Exception){Emitir(new{op="error",s="Revisa los ajustes."});}
        }
        trabajo.Cancel();login.Cancel();
        foreach(var c in canales.Values)c.Cancel();
    }
    static async Task Comprobar(bool descargar){
        var texto=await Servicios.Comprobar(descargar,false);
        Emitir(new{op="resultado",texto});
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
    static readonly Dictionary<string,CancellationTokenSource> canales=new Dictionary<string,CancellationTokenSource>();
    static readonly Dictionary<string,string> ciclos=new Dictionary<string,string>();
    static bool mantenimiento;
    static void Lanzar(Dictionary<string,string> a){
        string canal=Canal.Nombre(a["canal"]);
        if(canal=="")return;
        if(!mantenimiento){
            mantenimiento=true;
            var token=trabajo.Token;
            _=Task.Run(async()=>{while(!token.IsCancellationRequested){await Task.Delay(60000,token);await twitch.Mantener();}},token);
        }
        foreach(string grupo in new[]{"Vista","Obs","Chat"}){
            string ciclo=a.GetValueOrDefault("ciclo"+grupo,a.GetValueOrDefault("ciclo"));
            if(ciclo!=null && ciclos.GetValueOrDefault(grupo)==ciclo)continue;
            if(canales.TryGetValue(grupo,out var anterior))anterior.Cancel();
            ciclos[grupo]=ciclo;
            var nuevo=canales[grupo]=new CancellationTokenSource();
            var ct=nuevo.Token;
            if(grupo=="Vista"){
                _=Sondeo.Ejecutar(int.Parse(a["intervalo"])*1000,ct,t=>Canal.Consultar(canal,t,twitch),
                    (hora,r)=>{if(!ct.IsCancellationRequested)Emitir(new{op="vista",ciclo,valor=r.Item1,detalle=r.Item2});});
            }else if(grupo=="Obs" && a["fuente"]!=""){
                string extras=a.GetValueOrDefault("extras");
                (bool?,string,string,string)? ultimo=null;
                _=Obs.Vigilar(int.Parse(a["puerto"]),a["clave"],a["fuente"],
                    (mute,estado,rec,live)=>{
                        if(ct.IsCancellationRequested || ultimo==(mute,estado,rec,live))return;
                        ultimo=(mute,estado,rec,live);
                        Emitir(new{op="obs",ciclo,mute,estado,rec,live});
                    },ct,extras,texto=>{if(!ct.IsCancellationRequested)Emitir(new{op="datos",ciclo,texto});});
            }else if(grupo=="Chat" && a["chat"]=="1")IniciarChat(canal,ciclo,ct);
        }
    }
    static void IniciarChat(string canal,string ciclo,CancellationToken ct){
        var cache=new CacheChat(ct:ct);
        Action<string,byte[]> mostrar=(id,bytes)=>{
            if(!ct.IsCancellationRequested)Emitir(new{op="imagen",ciclo,id,bytes});
        };
        _=Chat.Escuchar(canal,Chat.ConInsignias(twitch,(accion,m)=>{
            if(ct.IsCancellationRequested)return;
            var partes=m==null?null:Emotes.Partes(m);
            if(partes!=null)foreach(var parte in partes)
                if(parte.id!=null)_=cache.Pedir(parte.id,mostrar);
            if(m!=null)foreach(string id in m.Iconos)
                _=cache.Pedir(id,mostrar);
            Emitir(new{op="chat",ciclo,accion,partes,insignias=m?.Iconos,rolesIconos=m?.RolesIconos,roles=m?.Roles,respuesta=m?.Respuesta,nombre=m?.Autor,texto=m?.Texto,color=m?.Color,id=m?.Id,usuario=m?.Usuario});
        },ct),ct);
    }
}
