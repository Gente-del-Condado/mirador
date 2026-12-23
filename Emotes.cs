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
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=262144};
    static readonly SemaphoreSlim cupo=new SemaphoreSlim(4);
    public static async Task<byte[]> Descargar(string id){
        await cupo.WaitAsync().ConfigureAwait(false);
        try{
            string ruta=id.StartsWith("badge:")?"badges/v1/"+id.Substring(6)+"/2":"emoticons/v2/"+id+"/static/dark/1.0";
            var b=await http.GetByteArrayAsync("https://static-cdn.jtvnw.net/"+ruta).ConfigureAwait(false);
            return b.Length>8 && b[0]==137 && b[1]==80?b:null;
        }catch(Exception){return null;}finally{cupo.Release();}
    }
}

// Las descargas pendientes también ocupan una plaza. El chat sigue aceptando
// imágenes nuevas cuando la caché se llena, sin lanzar una cola ilimitada.
sealed class CacheChat {
    readonly Func<string,Task<byte[]>> descargar;
    public CacheChat(Func<string,Task<byte[]>> descargar=null){this.descargar=descargar??Emotes.Descargar;}
    readonly HashSet<string> pendientes=new HashSet<string>();
    readonly LinkedList<string> recientes=new LinkedList<string>();
    readonly Dictionary<string,LinkedListNode<string>> indice=new Dictionary<string,LinkedListNode<string>>();
    public async Task Pedir(string id,Action<string,byte[]> actualizar){
        lock(pendientes){
            LinkedListNode<string> nodo;
            if(indice.TryGetValue(id,out nodo)){
                recientes.Remove(nodo);recientes.AddLast(nodo);return;
            }
            if(pendientes.Count>=256||!pendientes.Add(id))return;
        }
        byte[] bytes=await descargar(id);
        lock(pendientes){
            pendientes.Remove(id);
            if(bytes==null)return;
            if(indice.Count>=256){
                string viejo=recientes.First.Value;
                recientes.RemoveFirst();indice.Remove(viejo);
                actualizar(viejo,null);
            }
            indice[id]=recientes.AddLast(id);
            actualizar(id,bytes);
        }
    }
}
