using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

static class DiscoTest {
    static void Check(bool ok){if(!ok)throw new Exception("Error en caché de imágenes");}
    public static void Probar(){
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        var datos=Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==");
        long max=2*(datos.Length+32);
        try{
            var cache=new DiscoImagenes(dir,max);
            cache.Guardar("a",datos);
            Check(new DiscoImagenes(dir).Leer("a").SequenceEqual(datos));
            var archivo=Directory.GetFiles(dir).Single();
            var mal=File.ReadAllBytes(archivo);
            mal[mal.Length-2]^=1;
            File.WriteAllBytes(archivo,mal);
            Check(cache.Leer("a")==null&&!File.Exists(archivo));
            cache.Guardar("a",datos);
            File.SetLastWriteTimeUtc(archivo,DateTime.UtcNow.AddDays(-31));
            Check(cache.Leer("a")==null);
            cache.Guardar("a",datos);
            File.SetLastWriteTimeUtc(archivo,DateTime.UtcNow.AddDays(-1));
            cache.Guardar("b",datos);cache.Guardar("c",datos);
            Check(cache.Leer("a")==null && cache.Leer("b")!=null && cache.Leer("c")!=null);
            Check(Directory.GetFiles(dir).Sum(x=>new FileInfo(x).Length)<=max);
            var bloqueo=new DiscoImagenes(Directory.GetFiles(dir).First());
            bloqueo.Guardar("d",datos);
            Check(bloqueo.Leer("d")==null);
            var fin=new CancellationTokenSource();
            var pausa=new TaskCompletionSource<byte[]>();
            int descargas=0,entregas=0;
            var cola=new CacheChat(id=>{descargas++;return pausa.Task;},fin.Token);
            Action<string,byte[]> recibir=(id,b)=>entregas++;
            var tareas=Enumerable.Range(0,200).Select(i=>cola.Pedir("igual",recibir)).ToArray();
            fin.Cancel();pausa.SetResult(datos);Task.WaitAll(tareas);
            Check(descargas==1&&entregas==0);
            var reintento=new CacheChat(id=>{
                if(descargas++==1)throw new IOException();
                return Task.FromResult(datos);
            });
            for(int i=0;i<5;i++)reintento.Pedir("a",recibir).Wait();
            Check(entregas==1&&descargas==3);
        }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        Console.WriteLine("OK persistencia, integridad, caducidad, límite, fallo de disco, duplicados, cancelación y reintento");
    }
}
