using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Se comparten los catálogos entre los mensajes de una sola conexión IRC.
// Cada proveedor publica sus resultados sin esperar a las demás peticiones.
sealed class Proveedores {
    [DataContract] sealed class Datos {
        [DataMember] public bool animated {get;set;}
    }
    [DataContract] sealed class Entrada {
        [DataMember] public string id {get;set;}
        [DataMember] public string name {get;set;}
        [DataMember] public string code {get;set;}
        [DataMember] public Datos data {get;set;}
    }
    [DataContract] sealed class Lista {
        [DataMember] public Entrada[] emotes {get;set;}
        [DataMember] public Entrada[] emoteList {get;set;}
        [DataMember] public Lista emote_set {get;set;}
        [DataMember] public Entrada[] channelEmotes {get;set;}
        [DataMember] public Entrada[] sharedEmotes {get;set;}
    }
    [DataContract] sealed class FFZ {
        [DataMember] public int[] default_sets {get;set;}
        [DataMember] public Dictionary<string,Grupo> sets {get;set;}
    }
    [DataContract] sealed class Grupo {
        [DataMember] public Franja[] emoticons {get;set;}
    }
    [DataContract] sealed class Franja {
        [DataMember] public int id {get;set;}
        [DataMember] public string name {get;set;}
        [DataMember] public Dictionary<string,string> animated {get;set;}
    }
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
    }){Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=12582912};
    readonly Dictionary<string,string>[] tablas=new Dictionary<string,string>[7];
    readonly object bloqueo=new object();
    readonly CancellationToken token;
    string sala;
    public Proveedores(CancellationToken ct){token=ct;}
    public Task Cargar(string id){
        if(!string.IsNullOrEmpty(id)){
            if(!Regex.IsMatch(id,@"^[0-9]{1,24}$")||sala!=null)return Task.FromResult(0);
            sala=id;
        }
        bool global=string.IsNullOrEmpty(id);
        int n=global?3:0;
        string ruta=global?"emotes/global":"users/twitch/"+id;
        return Task.WhenAll(
            global?Leer(6,"https://api.ivr.fi/v2/twitch/emotes/sets?set_id=0"):Task.FromResult(0),
            Leer(n,"https://7tv.io/v3/"+(global?"emote-sets/global":ruta)),
            Leer(n+1,"https://api.betterttv.net/3/cached/"+ruta),
            Leer(n+2,"https://api.frankerfacez.com/v1/"+(global?"set/global":"room/id/"+id)));
    }
    // Guardar únicamente la tabla de nombres e identificadores, nunca las
    // respuestas completas de los proveedores ni las conversaciones.
    static readonly object disco=new object();
    static string Carpeta(){
        var raiz=DiscoImagenes.Ruta();
        return raiz==null?null:Path.Combine(raiz,"catalogos");
    }
    static string Archivo(string url){
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            var nombre=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url))).Replace("-","");
            return Path.Combine(Carpeta(),nombre+".cat");
        }
    }
    static bool Propio(FileInfo f){return Regex.IsMatch(f.Name,"^[A-F0-9]{64}\\.cat$");}
    public static void Limpiar(){
        lock(disco){
            var dir=Carpeta();
            if(!Directory.Exists(dir))return;
            foreach(var f in new DirectoryInfo(dir).GetFiles("*.cat"))if(Propio(f))f.Delete();
        }
    }
    internal bool Recuperar(int n,string url,TimeSpan edad){
        try{
            byte[] b;
            lock(disco){
                var f=new FileInfo(Archivo(url));
                if(!f.Exists||f.Length>2097152||f.Length<36||DateTime.UtcNow-f.LastWriteTimeUtc>edad)return false;
                b=File.ReadAllBytes(f.FullName);
            }
            var tabla=new Dictionary<string,string>(StringComparer.Ordinal);
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var r=new BinaryReader(new MemoryStream(b))){
                var firma=r.ReadBytes(32);
                if(!System.Linq.Enumerable.SequenceEqual(firma,sha.ComputeHash(b,32,b.Length-32)))return false;
                int count=r.ReadInt32();
                if(count<1||count>50000)return false;
                for(int i=0;i<count;i++){
                    var nombre=r.ReadString();var clave=r.ReadString();
                    if(nombre.Length>100||!Regex.IsMatch(clave,@"^(?:(?:7gif|7png|ffz|ffzgif|bttv):)?[a-zA-Z0-9_-]{1,80}$"))return false;
                    tabla[nombre]=clave;
                }
            }
            lock(bloqueo)tablas[n]=tabla;
            return true;
        }catch(Exception){return false;}
    }
    internal void Guardar(int n,string url){
        try{
            Dictionary<string,string> tabla;
            lock(bloqueo)tabla=tablas[n];
            if(tabla==null||tabla.Count==0)return;
            using(var buffer=new MemoryStream())
            using(var w=new BinaryWriter(buffer)){
                w.Write(tabla.Count);
                foreach(var par in tabla){w.Write(par.Key);w.Write(par.Value);}
                if(buffer.Length>2097152-32)return;
                lock(disco){
                    var dir=Directory.CreateDirectory(Carpeta());
                    var destino=Archivo(url);
                    var tmp=destino+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        using(var sha=System.Security.Cryptography.SHA256.Create())
                        using(var f=File.Open(tmp,FileMode.CreateNew,FileAccess.Write)){
                            var suma=sha.ComputeHash(buffer.GetBuffer(),0,(int)buffer.Length);
                            f.Write(suma,0,suma.Length);
                            buffer.Position=0;buffer.CopyTo(f);
                        }
                        if(File.Exists(destino))File.Replace(tmp,destino,null);
                        else File.Move(tmp,destino);
                    }finally{if(File.Exists(tmp))File.Delete(tmp);}
                    long usados=0;
                    var archivos=dir.GetFiles("*.cat");
                    Array.Sort(archivos,(a,b)=>b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                    int cantidad=0;
                    foreach(var f in archivos){
                        if(!Propio(f))continue;
                        if(++cantidad>128||f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-7)||usados+f.Length>16777216)f.Delete();
                        else usados+=f.Length;
                    }
                }
            }
        }catch(Exception){/* El catálogo en memoria sigue funcionando sin disco. */}
    }
    async Task Leer(int n,string url){
        try{
            if(await Task.Run(()=>Recuperar(n,url,TimeSpan.FromMinutes(10)),token).ConfigureAwait(false))return;
            using(var r=await http.GetAsync(url,token).ConfigureAwait(false)){
                if(r.StatusCode==HttpStatusCode.NotFound)return;
                r.EnsureSuccessStatusCode();
                byte[] raw=await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                await Task.Run(()=>{Importar(n,raw);Guardar(n,url);},token).ConfigureAwait(false);
            }
            return;
        }catch(Exception){
            if(token.IsCancellationRequested)return;
        }
        // El compilador clásico de Windows no admite await dentro de catch.
        await Task.Run(()=>Recuperar(n,url,TimeSpan.FromDays(7))).ConfigureAwait(false);
    }
    public void Importar(int n,byte[] raw){
        var res=new Dictionary<string,string>(StringComparer.Ordinal);
        Action<Entrada[]> agregar=lista=>{
            if(lista==null)return;
            foreach(var e in lista){
                if(e==null||!Regex.IsMatch(e.id??"","^[A-Za-z0-9_-]{1,80}$"))continue;
                string nombre=n!=6 && n%3==0?e.name:e.code;
                if(String.IsNullOrEmpty(nombre)||nombre.Length>100)continue;
                string prefijo=n==6?"":n%3==0?(e.data!=null&&e.data.animated?"7gif:":"7png:"):n%3==1?"bttv:":"ffz:";
                res[nombre]=prefijo+e.id;
            }
        };
        using(var s=new MemoryStream(raw)){
            if(n==6){
                foreach(var set in (Lista[])new DataContractJsonSerializer(typeof(Lista[])).ReadObject(s))
                    agregar(set.emoteList);
            }else if(n%3==2){
                var opciones=new DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true};
                var ffz=(FFZ)new DataContractJsonSerializer(typeof(FFZ),opciones).ReadObject(s);
                foreach(var grupo in ffz.sets){
                    if(n==5 && Array.IndexOf(ffz.default_sets,int.Parse(grupo.Key))<0)continue;
                    foreach(var e in grupo.Value.emoticons)
                        if(e.id>0 && !string.IsNullOrEmpty(e.name))
                            res[e.name]=(e.animated!=null&&e.animated.ContainsKey("1")?"ffzgif:":"ffz:")+e.id;
                }
            }else if(n%3==0||n==1){
                var datos=(Lista)new DataContractJsonSerializer(typeof(Lista)).ReadObject(s);
                if(n==1){agregar(datos.sharedEmotes);agregar(datos.channelEmotes);}
                else if(datos!=null)agregar(n==0 && datos.emote_set!=null?datos.emote_set.emotes:datos.emotes);
            }else agregar((Entrada[])new DataContractJsonSerializer(typeof(Entrada[])).ReadObject(s));
        }
        lock(bloqueo)tablas[n]=res;
    }
    public string Buscar(string nombre){
        string id;
        lock(bloqueo)foreach(var tabla in tablas)if(tabla!=null&&tabla.TryGetValue(nombre,out id))return id;
        return null;
    }
    public static string Url(string id){
        int pos=id.IndexOf(':');
        string clave=id.Substring(pos+1);
        switch(pos<0?"":id.Substring(0,pos)){
            case "7gif":return "https://cdn.7tv.app/emote/"+clave+"/1x.gif";
            case "7png":return "https://cdn.7tv.app/emote/"+clave+"/1x.png";
            case "bttv":return "https://cdn.betterttv.net/emote/"+clave+"/1x";
            case "ffz":return "https://cdn.frankerfacez.com/emote/"+clave+"/1";
            case "ffzgif":return "https://cdn.frankerfacez.com/emote/"+clave+"/animated/1.gif";
            case "badge":return "https://static-cdn.jtvnw.net/badges/v1/"+clave+"/2";
            default:return "https://static-cdn.jtvnw.net/emoticons/v2/"+clave+"/default/dark/1.0";
        }
    }
}
