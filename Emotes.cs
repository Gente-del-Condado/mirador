using System.IO;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Los índices IRC cuentan puntos de código, no unidades UTF-16.
static class Emotes {
    public sealed class Parte {
        public string texto {get;set;}
        public string id {get;set;}
    }
    public static List<Parte> Partes(Mensaje m){
        var nativas=Nativas(m);
        if(m.Catalogos==null)return nativas;
        var resultado=new List<Parte>();
        foreach(var p in nativas){
            if(p.id!=null){resultado.Add(p);continue;}
            int inicio=0;
            foreach(Match token in Regex.Matches(p.texto,@"\S+")){
                string id=m.Catalogos.Buscar(token.Value);
                if(id==null)continue;
                if(token.Index>inicio)resultado.Add(new Parte{texto=p.texto.Substring(inicio,token.Index-inicio)});
                resultado.Add(new Parte{texto=token.Value,id=id});
                inicio=token.Index+token.Length;
            }
            if(inicio<p.texto.Length)resultado.Add(new Parte{texto=p.texto.Substring(inicio)});
        }
        return resultado;
    }
    static List<Parte> Nativas(Mensaje m){
        var partes=new List<Parte>();
        string texto=m.Texto??"";
        if(string.IsNullOrEmpty(m.Emotes)){
            partes.Add(new Parte{texto=texto});return partes;
        }
        var puntos=new List<int>();
        for(int i=0;i<texto.Length;i++)if(!Char.IsLowSurrogate(texto[i]))puntos.Add(i);
        puntos.Add(texto.Length);
        var rangos=new SortedDictionary<int,Parte>();
        foreach(var grupo in m.Emotes.Split('/')){
            int sep=grupo.IndexOf(':');
            if(sep<=0)continue;
            string id=grupo.Substring(0,sep);
            if(!Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{1,100}$"))continue;
            foreach(var rango in grupo.Substring(sep+1).Split(',')){
                var match=Regex.Match(rango,@"^([0-9]{1,4})-([0-9]{1,4})$");
                if(!match.Success)continue;
                int a=int.Parse(match.Groups[1].Value),b=int.Parse(match.Groups[2].Value)+1;
                if(a>=b||b>=puntos.Count)continue;
                rangos[puntos[a]]=new Parte{id=id,texto=texto.Substring(puntos[a],puntos[b]-puntos[a])};
            }
        }
        int cursor=0;
        foreach(var r in rangos){
            if(r.Key<cursor)continue;
            if(r.Key>cursor)partes.Add(new Parte{texto=texto.Substring(cursor,r.Key-cursor)});
            partes.Add(r.Value);cursor=r.Key+r.Value.texto.Length;
        }
        if(cursor<texto.Length)partes.Add(new Parte{texto=texto.Substring(cursor)});
        return partes;
    }
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=2097152};
    static Emotes(){http.DefaultRequestHeaders.UserAgent.ParseAdd("Mirador/2.3");}
    static readonly SemaphoreSlim cupo=new SemaphoreSlim(4);
    internal static bool Valida(byte[] b){
        if(b.Length<24)return false;
        int w,h;
        if(b[0]==71 && b[1]==73 && b[2]==70){
            w=b[6]+256*b[7];h=b[8]+256*b[9];
        }else if(b[0]==137 && b[1]==80 && b[2]==78 && b[3]==71 && b[16]+b[17]+b[20]+b[21]==0){
            w=b[18]*256+b[19];h=b[22]*256+b[23];
        }else return false;
        return w>0&&h>0&&w<=512&&h<=512;
    }
    static readonly DiscoImagenes disco=new DiscoImagenes(DiscoImagenes.Ruta());
    public static int Limpiar(){Proveedores.Limpiar();return disco.Limpiar();}
    public static Task<byte[]> Descargar(string id){return Obtener(id,CancellationToken.None);}
    public static async Task<byte[]> Obtener(string id,CancellationToken ct){
        await cupo.WaitAsync(ct).ConfigureAwait(false);
        try{
            string url=Proveedores.Url(id);
            for(int intento=0;intento<2;intento++){
                ct.ThrowIfCancellationRequested();
                var guardada=await Task.Run(()=>disco.Leer(url),ct).ConfigureAwait(false);
                if(guardada!=null)return guardada;
                try{
                    using(var r=await http.GetAsync(url,ct).ConfigureAwait(false)){
                        if(r.IsSuccessStatusCode){
                            var b=await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                            if(Valida(b)){
                                await Task.Run(()=>disco.Guardar(url,b),ct).ConfigureAwait(false);
                                return b;
                            }
                        }
                    }
                }catch(HttpRequestException){}catch(TaskCanceledException){ct.ThrowIfCancellationRequested();}
                if(intento==0){
                    if(id.StartsWith("badge:"))url=url.Substring(0,url.Length-1)+"1";
                    else if(!id.Contains(":"))url=url.Replace("/default/dark/1.0","/static/dark/2.0");
                    await Task.Delay(250,ct).ConfigureAwait(false);
                }
            }
            return null;
        }finally{cupo.Release();}
    }
}

// Solo imágenes. Cada archivo lleva la suma de su contenido y se publica
// mediante un cambio de nombre tras completar la escritura.
sealed class DiscoImagenes {
    readonly string ruta;
    readonly long limite;
    readonly object candado=new object();
    long usados;
    int cantidad;
    bool iniciado;
    public static string Ruta(){
        bool win=Environment.OSVersion.Platform==PlatformID.Win32NT;
        string baseDir=Environment.GetEnvironmentVariable(win?"LOCALAPPDATA":"XDG_CACHE_HOME");
        if(string.IsNullOrEmpty(baseDir)||!Path.IsPathRooted(baseDir)){
            baseDir=Environment.GetFolderPath(win?Environment.SpecialFolder.LocalApplicationData:Environment.SpecialFolder.UserProfile);
            if(string.IsNullOrEmpty(baseDir))return null;
            if(!win)baseDir=Path.Combine(baseDir,".cache");
        }
        return Path.Combine(baseDir,win?"Mirador":"mirador","imagenes-v1");
    }
    public DiscoImagenes(string ruta,long limite=64*1024*1024){this.ruta=ruta;this.limite=limite;}
    static byte[] Suma(byte[] b){
        using(var sha=System.Security.Cryptography.SHA256.Create())return sha.ComputeHash(b);
    }
    string Archivo(string url){
        return Path.Combine(ruta,BitConverter.ToString(Suma(System.Text.Encoding.UTF8.GetBytes(url))).Replace("-","")+".img");
    }
    void Revisar(long reserva){
        var dir=Directory.CreateDirectory(ruta);
        foreach(var tmp in dir.GetFiles("*.img.*.tmp")){
            if(Regex.IsMatch(tmp.Name,@"^[A-F0-9]{64}\.img\.[a-f0-9]{32}\.tmp$") &&
               tmp.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-1))tmp.Delete();
        }
        var archivos=new List<FileInfo>();
        usados=0;cantidad=0;
        var fecha=DateTime.UtcNow.AddDays(-30);
        foreach(var f in dir.GetFiles("*.img")){
            if(!Regex.IsMatch(f.Name,@"^[A-F0-9]{64}\.img$"))continue;
            if(f.LastWriteTimeUtc<fecha){f.Delete();continue;}
            usados+=f.Length;cantidad++;archivos.Add(f);
        }
        archivos.Sort((a,b)=>a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
        foreach(var f in archivos){
            if(usados+reserva<=limite && cantidad+(reserva>0?1:0)<=1024)break;
            usados-=f.Length;cantidad--;f.Delete();
        }
        iniciado=true;
    }
    public int Limpiar(){
        lock(candado){
            iniciado=false;int n=0;
            if(!Directory.Exists(ruta))return 0;
            foreach(var f in new DirectoryInfo(ruta).GetFiles("*.img")){
                if(!Regex.IsMatch(f.Name,@"^[A-F0-9]{64}\.img$"))continue;
                f.Delete();n++;
            }
            return n;
        }
    }
    public byte[] Leer(string url){
        if(ruta==null)return null;
        lock(candado)try{
            if(!iniciado)Revisar(0);
            var f=new FileInfo(Archivo(url));
            if(!f.Exists)return null;
            if(f.Length>=56 && f.Length<=2097152+32 && f.LastWriteTimeUtc>=DateTime.UtcNow.AddDays(-30)){
                using(var r=new BinaryReader(f.OpenRead())){
                    var firma=r.ReadBytes(32);
                    var b=r.ReadBytes((int)f.Length-32);
                    if(Emotes.Valida(b)&&System.Linq.Enumerable.SequenceEqual(firma,Suma(b)))return b;
                }
            }
            f.Delete();iniciado=false;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        return null;
    }
    public void Guardar(string url,byte[] b){
        if(ruta==null||b.Length+32>limite||b.Length>2097152||!Emotes.Valida(b))return;
        lock(candado)try{
            string destino=Archivo(url);
            if(File.Exists(destino))return;
            if(!iniciado||usados+b.Length+32>limite||cantidad>=1024)Revisar(b.Length+32);
            string tmp=destino+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var w=new BinaryWriter(File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))){
                    w.Write(Suma(b));w.Write(b);
                }
                File.Move(tmp,destino);
                usados+=b.Length+32;cantidad++;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }catch(IOException){iniciado=false;}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
}

// Las descargas pendientes también ocupan una plaza. El chat sigue aceptando
// imágenes nuevas cuando la caché se llena, sin lanzar una cola ilimitada.
sealed class CacheChat {
    readonly Func<string,Task<byte[]>> descargar;
    readonly CancellationToken ct;
    public CacheChat(Func<string,Task<byte[]>> descargar=null,CancellationToken ct=default(CancellationToken)){
        this.ct=ct;
        this.descargar=descargar??(id=>Emotes.Obtener(id,ct));
    }
    // Estimación del coste residente: bytes originales y superficies RGBA.
    const long MaxBytes=32L*1024*1024;
    long ocupados;
    readonly Dictionary<string,long> pesos=new Dictionary<string,long>();
    static long Peso(byte[] b){
        if(!Emotes.Valida(b))return b.Length;
        bool gif=b[0]==71;
        int w=gif?b[6]+256*b[7]:b[18]*256+b[19];
        int h=gif?b[8]+256*b[9]:b[22]*256+b[23];
        return b.Length+(long)w*h*(gif?12:4);
    }
    readonly HashSet<string> pendientes=new HashSet<string>();
    readonly LinkedList<string> recientes=new LinkedList<string>();
    readonly Dictionary<string,LinkedListNode<string>> indice=new Dictionary<string,LinkedListNode<string>>();
    public async Task Pedir(string id,Action<string,byte[]> actualizar){
        lock(pendientes){
            LinkedListNode<string> nodo;
            if(indice.TryGetValue(id,out nodo)){
                recientes.Remove(nodo);recientes.AddLast(nodo);return;
            }
            if(ct.IsCancellationRequested||pendientes.Count>=256||!pendientes.Add(id))return;
        }
        byte[] bytes=null;
        try{bytes=await descargar(id);}
        catch(OperationCanceledException){}
        catch(HttpRequestException){}
        catch(IOException){}
        catch(ArgumentException){}
        finally{
            if(bytes==null){
                lock(pendientes)pendientes.Remove(id);
            }
        }
        if(bytes==null)return;
        lock(pendientes){
            pendientes.Remove(id);
            if(ct.IsCancellationRequested)return;
            long peso=Peso(bytes);
            while(indice.Count>0 && (indice.Count>=256 || ocupados+peso>MaxBytes)){
                string viejo=recientes.First.Value;
                recientes.RemoveFirst();indice.Remove(viejo);
                ocupados-=pesos[viejo];pesos.Remove(viejo);
                actualizar(viejo,null);
            }
            pesos[id]=peso;ocupados+=peso;
            indice[id]=recientes.AddLast(id);
            actualizar(id,bytes);
        }
    }
}
