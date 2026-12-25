using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

static class Servicios {
    public const string VersionActual="2.0";
    const string repo="https://github.com/Gente-del-Condado/mirador/releases/";
    [DataContract] class Release {
        [DataMember] public string tag_name {get;set;}
    }
    static readonly HttpClient cliente=new HttpClient{Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=32*1024*1024};
    static Servicios(){cliente.DefaultRequestHeaders.UserAgent.ParseAdd("Mirador/"+VersionActual);}
    static Version Normalizar(string actual){var v=new Version(actual);return new Version(v.Major,v.Minor,Math.Max(0,v.Build));}
    public static bool Nueva(string etiqueta){
        Version v;
        return Regex.IsMatch(etiqueta??"",@"^v?\d+\.\d+(\.\d+)?$")&&Version.TryParse(etiqueta.TrimStart('v'),out v)
            && new Version(v.Major,v.Minor,Math.Max(0,v.Build))>Normalizar(VersionActual);
    }
    public static async Task<string> Comprobar(bool descargar,bool windows){
        try{
            var json=await cliente.GetByteArrayAsync("https://api.github.com/repos/Gente-del-Condado/mirador/releases/latest");
            string tag;
            using(var m=new MemoryStream(json))tag=((Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(m)).tag_name;
            if(!Nueva(tag))return "No hay una versión más reciente.";
            if(!descargar)return "Disponible Mirador "+tag;
            string url=repo+"download/"+tag+"/";
            string archivo="Mirador-"+tag.TrimStart('v')+(windows?"-Windows.zip":"-Linux.tar.gz");
            var sumas=await cliente.GetStringAsync(url+"SHA256SUMS");
            var bytes=await cliente.GetByteArrayAsync(url+archivo);
            if(!Verificar(bytes,archivo,sumas))return "La descarga no superó la verificación.";
            var dir=Path.Combine(DiscoImagenes.Ruta(),"..","actualizaciones");
            Directory.CreateDirectory(dir);
            var destino=Path.GetFullPath(Path.Combine(dir,archivo));
            if(!File.Exists(destino)){
                string tmp=destino+"."+Guid.NewGuid().ToString("N");
                try{
                    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))await f.WriteAsync(bytes,0,bytes.Length);
                    File.Move(tmp,destino);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }else if(!Verificar(File.ReadAllBytes(destino),archivo,sumas))return "Ya existe un paquete local diferente.";
            return "Descarga verificada · "+destino;
        }catch(Exception){return "No se pudo consultar o descargar la versión de GitHub.";}
    }
    public static bool Verificar(byte[] bytes,string nombre,string sumas){
        using(var sha=SHA256.Create()){
            string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
            foreach(string linea in sumas.Split('\n'))
                if(string.Equals(linea.Trim(),hash+"  "+nombre,StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }
}
