using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;

partial class Mirador {
    PantallaChat chat;
    Form ajustesChat;
    string estadoChat="Desactivado";
    System.Threading.CancellationTokenSource lector;
    void ArrancarChat(){
        if(lector!=null)lector.Cancel();
        if(chat!=null){chat.Close();chat=null;}
        estadoChat="Desactivado";
        if((int)cfg.GetValue("Chat",0)==0||canal=="")return;
        chat=new PantallaChat(this);chat.Show();
        var ui=System.Threading.SynchronizationContext.Current;
        lector=new System.Threading.CancellationTokenSource();
        var ct=lector.Token;
        string nombre=canal;
        var cola=new Queue<KeyValuePair<string,Mensaje>>();
        bool enviado=false;
        System.Threading.SendOrPostCallback entregar=null;
        entregar=_=>{
            for(int i=0;i<64;i++){
                KeyValuePair<string,Mensaje> dato;
                lock(cola){
                    if(ct.IsCancellationRequested||IsDisposed){cola.Clear();return;}
                    if(cola.Count==0){enviado=false;return;}
                    dato=cola.Dequeue();
                }
                if(dato.Value==null)estadoChat=dato.Key;
                else chat.Recibir(dato.Key,dato.Value);
            }
            ui.Post(entregar,null);
        };
        System.Threading.Tasks.Task.Run(()=>Chat.Escuchar(nombre,Chat.ConInsignias(twitch,(accion,m)=>{
            lock(cola){
                if(ct.IsCancellationRequested)return;
                cola.Enqueue(new KeyValuePair<string,Mensaje>(accion,m));
                if(enviado)return;
                enviado=true;
            }
            ui.Post(entregar,null);
        },ct),ct));
    }
    void AjustarChat(){
        if(ajustes!=null&&seccionChat!=null){seccionChat();ajustes.Activate();return;}
        if(ajustesChat!=null){ajustesChat.Activate();return;}
        var f=ajustesChat=new Form{Text="Chat de Twitch · Mirador",ClientSize=new Size(398,392),
            Font=new Font("Segoe UI",10),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,TopMost=true,Icon=tray.Icon,BackColor=Color.FromArgb(26,24,36),ForeColor=Color.White};
        var activo=new CheckBox{Left=20,Top=16,AutoSize=true,Text="Mostrar el chat de Twitch",Checked=chat!=null};
        var estado=new Label{Left=20,Top=49,Width=360,Height=27,Text=estadoChat};
        f.Controls.AddRange(new Control[]{activo,estado});
        var vista=chat??new PantallaChat(this);
        vista.Edicion(true);
        var original=vista.Location;
        int[] valores={vista.Width,vista.Height,vista.letra,vista.segundos,vista.fondo};
        string[] nombres={"Ancho en píxeles","Alto en píxeles","Tamaño de letra","Ocultar tras (s) · 0 conserva","Fondo negro (%)"};
        string[] claves={"ChatW","ChatH","ChatPx","ChatTiempo","ChatFondo"};
        int[] min={180,90,12,0,0},max={1920,1440,48,3600,100};
        var campos=new NumericUpDown[5];
        Action aplicar=()=>{
            vista.Size=new Size((int)campos[0].Value,(int)campos[1].Value);
            vista.letra=(int)campos[2].Value;vista.segundos=(int)campos[3].Value;vista.fondo=(int)campos[4].Value;
            if(activo.Checked)vista.Show();else vista.Hide();
            vista.sucio=true;
        };
        for(int i=0;i<5;i++){
            int y=81+i*39;
            f.Controls.Add(new Label{Left=20,Top=y+3,Text=nombres[i],AutoSize=true});
            campos[i]=new NumericUpDown{Left=273,Top=y,Width=103,Minimum=min[i],Maximum=max[i],Value=valores[i]};
            campos[i].ValueChanged+=(s,e)=>aplicar();f.Controls.Add(campos[i]);
        }
        VincularRueda(f,vista,campos[2]);
        vista.redimensionar=(w,h)=>{
            campos[0].Value=Math.Max(min[0],Math.Min(max[0],w));
            campos[1].Value=Math.Max(min[1],Math.Min(max[1],h));
        };
        var ayuda=new Label{Text="Arrastra el chat o su esquina inferior derecha.\nRueda para cambiar la letra. Ctrl + Alt + F10 guarda.",Left=20,Top=278,Width=365,Height=50};
        var ok=new Button{Text="Guardar chat",Left=20,Top=334,Width=356,Height=40,BackColor=Color.FromArgb(108,65,215),FlatStyle=FlatStyle.Flat};
        f.Controls.AddRange(new Control[]{ayuda,ok});
        f.AcceptButton=ok;
        bool guardar=false;
        ok.Click+=(s,e)=>{guardar=true;f.Close();};
        activo.CheckedChanged+=(s,e)=>aplicar();
        var reloj=new Timer{Interval=500};reloj.Tick+=(s,e)=>estado.Text=estadoChat;reloj.Start();
        f.FormClosed+=(s,e)=>{
            reloj.Dispose();vista.redimensionar=null;ajustesChat=null;
            if(guardar){
                cfg.SetValue("Chat",activo.Checked?1:0);
                for(int i=0;i<5;i++)cfg.SetValue(claves[i],(int)campos[i].Value);
                cfg.SetValue("ChatX",vista.Left);cfg.SetValue("ChatY",vista.Top);GuardarPerfil();
            }else{
                vista.Location=original;vista.Size=new Size(valores[0],valores[1]);vista.letra=valores[2];vista.segundos=valores[3];vista.fondo=valores[4];
            }
            if(vista!=chat)vista.Close();
            else{vista.Edicion(false);vista.Show();}
            if(guardar && activo.Checked!=(chat!=null))ArrancarChat();
        };
        f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
        aplicar();f.Show();
    }
    sealed class PantallaChat:Form {
        public int letra,segundos,fondo;
        bool pendiente=true;
        public long repintados,recibidos;
        public int Animados{
            get{int n=0;foreach(var i in visibles)if(i.Animado)n++;return n;}
        }
        double costeMs;
        int IntervaloAnimacion(){
            switch(app.N("rendimiento")){
                case 1:return costeMs>=3 || sprites.Count>=24?50:34;
                case 2:return 34;
                case 3:return 50;
                case 4:return 100;
                default:return 33;
            }
        }
        public bool sucio{
            get{return pendiente;}
            set{
                pendiente=value;
                if(value && Visible && !IsDisposed && (!timer.Enabled||timer.Interval>33)){
                    timer.Interval=33;timer.Start();
                }
            }
        }
        readonly System.Threading.CancellationTokenSource cierre=new System.Threading.CancellationTokenSource();
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mensaje,List<Emotes.Parte>> partes=
            new System.Runtime.CompilerServices.ConditionalWeakTable<Mensaje,List<Emotes.Parte>>();
        bool editar;
        readonly List<Mensaje> mensajes=new List<Mensaje>();
        readonly Timer timer=new Timer{Interval=33};
        public Action<int,int> redimensionar;
        Point inicio;
        Size dimensiones;
        bool esquina,arrastrando;
        bool EnEsquina(Point p){return p.X>=Width-26 && p.Y>=Height-26;}
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000|(editar?0:0x20);return p;}
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        public void LeerPerfil(Microsoft.Win32.RegistryKey cfg){
            Location=new Point((int)cfg.GetValue("ChatX",32),(int)cfg.GetValue("ChatY",158));
            Size=new Size((int)cfg.GetValue("ChatW",420),(int)cfg.GetValue("ChatH",310));
            letra=(int)cfg.GetValue("ChatPx",21);segundos=(int)cfg.GetValue("ChatTiempo",60);fondo=Math.Max(0,Math.Min(100,(int)cfg.GetValue("ChatFondo",0)));
            sucio=true;
        }
        readonly Mirador app;
        public PantallaChat(Mirador m){
            app=m;
            cache=new CacheChat(ct:cierre.Token);
            var cfg=m.cfg;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            LeerPerfil(cfg);
            Shown+=(s,e)=>SetWindowDisplayAffinity(Handle,0x11);
            VisibleChanged+=(s,e)=>{if(Visible)sucio=true;else{timer.Stop();SoltarCapas();}};
            MouseDown+=(s,e)=>{
                if(!editar || e.Button!=MouseButtons.Left)return;
                arrastrando=true;esquina=EnEsquina(e.Location);dimensiones=Size;
                inicio=e.Location;Capture=true;
            };
            MouseMove+=(s,e)=>{
                if(!editar)return;
                if(!arrastrando){
                    Cursor=EnEsquina(e.Location)?Cursors.SizeNWSE:Cursors.SizeAll;return;
                }
                var delta=new Point(e.X-inicio.X,e.Y-inicio.Y);
                if(esquina && redimensionar!=null)redimensionar(dimensiones.Width+delta.X,dimensiones.Height+delta.Y);
                else Location=new Point(Left+delta.X,Top+delta.Y);
            };
            MouseUp+=(s,e)=>{app.AjustarBorde(this);arrastrando=false;Capture=false;sucio=true;};
            MouseCaptureChanged+=(s,e)=>{if(!Capture)arrastrando=false;};
            timer.Tick+=(s,e)=>{
                timer.Stop();
                if(!Visible)return;
                var ahora=DateTime.UtcNow;
                if(!editar && segundos>0 && mensajes.RemoveAll(x=>(ahora-x.Hora).TotalSeconds>=segundos)>0)pendiente=true;
                long ms=reloj.ElapsedMilliseconds;
                bool animar=false;
                foreach(var icono in visibles)if(icono.Avanzar(ms))animar=true;
                int fade=Math.Min(segundos,app.N("fundido"))*1000;
                long restante=(!editar && segundos>0 && mensajes.Count>0)
                    ?segundos*1000L-(long)(ahora-mensajes[0].Hora).TotalMilliseconds:long.MaxValue;
                if(restante<=fade)pendiente=true;
                long inicioPintura=reloj.ElapsedTicks;
                if(pendiente)Dibujar();
                else if(animar)Fotograma();
                if(animar)costeMs=.85*costeMs+150.0*(reloj.ElapsedTicks-inicioPintura)/System.Diagnostics.Stopwatch.Frequency;
                // Despertar solo para el siguiente fotograma o caducidad.
                long espera=long.MaxValue;
                foreach(var icono in visibles)espera=Math.Min(espera,icono.Espera(ms));
                // La cadencia limita las animaciones, no los mensajes ni su caducidad.
                if(espera!=long.MaxValue)espera=Math.Max(IntervaloAnimacion(),espera);
                if(!editar && segundos>0 && mensajes.Count>0)
                    espera=Math.Min(espera,restante<=fade?50:restante-fade);
                if(espera!=long.MaxValue){
                    timer.Interval=(int)Math.Max(33,Math.Min(espera,60000));
                    timer.Start();
                }
            };
            Disposed+=CerrarChat;
        }
        void CerrarChat(object sender,EventArgs e){
            Disposed-=CerrarChat;
            timer.Dispose();
            cierre.Cancel();cierre.Dispose();
            SoltarCapas();
            foreach(var b in iconos.Values)if(b!=null)b.Dispose();
            iconos.Clear();
        }
        readonly Mensaje ejemplo=new Mensaje{
            Autor="Mirador",Roles="[MOD] [SUB] ",Texto="Así se verá tu chat Kappa",Color="#67F5CA",
            Iconos=new[]{"badge:3267646d-33f0-4b17-b3df-f923a41db1d0","badge:5d9f2208-5dd8-11e7-8513-2ff4adfae661"},
            RolesIconos=new[]{"MOD","SUB"},Emotes="25:20-24"
        };
        public void Edicion(bool activa){
            editar=activa;UpdateStyles();Cursor=activa?Cursors.SizeAll:Cursors.Default;sucio=true;
            if(activa && mensajes.Count==0){
                foreach(string id in ejemplo.Iconos)Descargar(id);
                Descargar("25");
            }
        }
        public void Recibir(string accion,Mensaje m){
            if(accion=="mensaje" || accion=="actualizar"){
                int fila=mensajes.FindIndex(x=>x.Id==m.Id);
                if(accion=="actualizar"){
                    if(fila<0)return;
                    mensajes[fila]=m;
                }else{
                    if(!String.IsNullOrEmpty(m.Id)&&fila>=0)return;
                    recibidos++;mensajes.Add(m);if(mensajes.Count>100)mensajes.RemoveAt(0);
                }
                partes.Remove(m);
                foreach(string id in m.Iconos)Descargar(id);
                foreach(var parte in partes.GetValue(m,Emotes.Partes))if(parte.id!=null)Descargar(parte.id);
            }else if(accion=="quitar")mensajes.RemoveAll(x=>x.Id==m.Id);
            else if(accion=="borrar")mensajes.RemoveAll(x=>m.Usuario==""||x.Usuario==m.Usuario);
            sucio=true;
        }
        // GDI+ necesita que el flujo siga abierto mientras decodifica el GIF.
        sealed class Icono:IDisposable {
            readonly System.IO.MemoryStream flujo;
            public readonly Image imagen;
            readonly int[] tiempos;
            public readonly string huella;
            int paso,seleccionado;
            public int Paso {get{return paso;}}
            public int Cantidad {get{return tiempos==null?1:tiempos.Length;}}
            public Image Actual {
                get{
                    if(seleccionado!=paso){
                        imagen.SelectActiveFrame(FrameDimension.Time,paso);
                        seleccionado=paso;
                    }
                    return imagen;
                }
            }
            long siguiente;
            public Icono(byte[] bytes){
                flujo=new System.IO.MemoryStream(bytes,false);
                try{
                    imagen=Image.FromStream(flujo);
                    if(bytes[0]!=71)return;
                    int count=imagen.GetFrameCount(System.Drawing.Imaging.FrameDimension.Time);
                    if(count<2)return;
                    using(var sha=System.Security.Cryptography.SHA256.Create())
                        huella=Convert.ToBase64String(sha.ComputeHash(bytes));
                    byte[] metadata=null;
                    try{metadata=imagen.GetPropertyItem(0x5100).Value;}catch(ArgumentException){}
                    tiempos=new int[count];
                    for(int n=0;n<count;n++){
                        int t=metadata!=null&&metadata.Length>=4*(n+1)?BitConverter.ToInt32(metadata,4*n):10;
                        tiempos[n]=t>0&&t<=6000?Math.Max(20,t*10):100;
                    }
                }catch{Dispose();throw;}
            }
            public bool Animado{get{return tiempos!=null;}}
            public long Espera(long ahora){
                if(tiempos==null)return long.MaxValue;
                if(siguiente==0)siguiente=ahora+tiempos[paso];
                return siguiente-ahora;
            }
            public bool Avanzar(long ahora){
                if(tiempos==null)return false;
                if(siguiente==0 || ahora-siguiente>1000)siguiente=ahora+tiempos[paso];
                if(ahora<siguiente)return false;
                do{
                    paso=(paso+1)%tiempos.Length;
                    siguiente+=tiempos[paso];
                }while(ahora>=siguiente);
                return true;
            }
            public void Dispose(){if(imagen!=null)imagen.Dispose();flujo.Dispose();}
        }
        readonly System.Diagnostics.Stopwatch reloj=System.Diagnostics.Stopwatch.StartNew();
        readonly HashSet<Icono> visibles=new HashSet<Icono>();
        readonly Dictionary<string,Icono> iconos=new Dictionary<string,Icono>();

        readonly CacheChat cache;
        async void Descargar(string id){
            await cache.Pedir(id,ActualizarImagen);
        }
        void ActualizarImagen(string id,byte[] bytes){
            if(IsDisposed)return;
            Icono anterior;
            if(iconos.TryGetValue(id,out anterior)){sucio=true;visibles.Remove(anterior);anterior.Dispose();iconos.Remove(id);}
            if(bytes==null){sucio=true;return;}
            try{
                iconos[id]=new Icono(bytes);
                sucio=true;
            }catch(ArgumentException){}catch(System.Runtime.InteropServices.ExternalException){}
        }
        string Preparar(Mensaje m,string nick,List<CharacterRange> rangos,List<Icono> dibujos){
            if(string.IsNullOrEmpty(m.Emotes)&&m.Catalogos==null)return nick+m.Texto;
            var sb=new System.Text.StringBuilder(nick);
            foreach(var parte in partes.GetValue(m,Emotes.Partes)){
                Icono bmp;
                if(dibujos.Count<32 && parte.id!=null && iconos.TryGetValue(parte.id,out bmp) && bmp!=null){
                    int ancho=(int)Math.Ceiling(app.N("emote")/25.0*Math.Min(3.0,Math.Max(1.0,(double)bmp.imagen.Width/bmp.imagen.Height)));
                    rangos.Add(new CharacterRange(sb.Length,ancho));dibujos.Add(bmp);sb.Append('\u00a0',ancho);
                }else sb.Append(parte.texto);
            }
            return sb.ToString();
        }
        // Mantener la tipografía y los elementos fijos entre fotogramas.
        // Siempre invalidar al cambiar de perfil, mensaje, tamaño o imagen.
        // Reservar ciclos completos solo para GIF visibles. Se generan bajo demanda.
        // Limitar tanto los píxeles como el número de objetos GDI+.
        sealed class Ciclo : IDisposable {
            public readonly Size tamano;
            public readonly Bitmap[] cuadros;
            public readonly long bytes;
            public Ciclo(Size size,int n,long peso){
                tamano=size;cuadros=new Bitmap[n];bytes=peso;
            }
            public Bitmap Obtener(Icono icono){
                int indice=icono.Paso;
                if(cuadros[indice]!=null)return cuadros[indice];
                var bmp=new Bitmap(tamano.Width,tamano.Height,PixelFormat.Format32bppPArgb);
                try{
                    using(var g=Graphics.FromImage(bmp)){
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.DrawImage(icono.Actual,new Rectangle(Point.Empty,tamano));
                    }
                    return cuadros[indice]=bmp;
                }catch{bmp.Dispose();throw;}
            }
            public void Dispose(){foreach(var b in cuadros)if(b!=null)b.Dispose();}
        }
        // Contenido y dimensiones identifican los fotogramas escalados.
        // Cada ID conserva su posición temporal, incluso si comparte los píxeles.
        readonly Dictionary<string,Ciclo> ciclos=new Dictionary<string,Ciclo>();
        void PrepararCiclos(){
            long libres=8*1024*1024;
            int cuadros=1024;
            var usados=new HashSet<string>();
            foreach(var sprite in sprites){
                var size=sprite.rect.Size;
                sprite.clave=sprite.icono.huella+":"+size.Width+"x"+size.Height;
                usados.Add(sprite.clave);
            }
            foreach(var clave in new List<string>(ciclos.Keys)){
                var ciclo=ciclos[clave];
                if(!usados.Contains(clave)){
                    ciclo.Dispose();ciclos.Remove(clave);
                }else{libres-=ciclo.bytes;cuadros-=ciclo.cuadros.Length;}
            }
            foreach(var sprite in sprites){
                var size=sprite.rect.Size;
                int n=sprite.icono.Cantidad;
                long bytes=4L*size.Width*size.Height*n;
                if(size.Width<=0||size.Height<=0)continue;
                Ciclo ciclo;
                if(!ciclos.TryGetValue(sprite.clave,out ciclo) && bytes<=libres && n<=cuadros){
                    ciclos[sprite.clave]=ciclo=new Ciclo(size,n,bytes);
                    libres-=bytes;cuadros-=n;
                }
                sprite.ciclo=ciclo;
            }
        }
        sealed class Sprite {
            public string clave;
            public Ciclo ciclo;
            public int mostrado=-1;
            public Icono icono;
            public Rectangle rect;
        }
        // Superficie BGRA compartida por GDI+ y UpdateLayeredWindow.
        // Evita convertir y copiar todo el chat a un HBITMAP por cada GIF.
        [StructLayout(LayoutKind.Sequential)]
        struct Cabecera {
            public int largo,ancho,alto;
            public ushort planos,bits;
            public int compresion,bytes,x,y,colores,importantes;
        }
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateDIBSection(IntPtr dc,ref Cabecera datos,uint uso,out IntPtr bits,IntPtr archivo,uint offset);
        Bitmap fondoFijo,compuesto;
        IntPtr superficie,dcChat;
        // Estructura nativa de UpdateLayeredWindowIndirect. Los punteros apuntan
        // a una sola reserva de coordenadas, reutilizada hasta ocultar el chat.
        [StructLayout(LayoutKind.Sequential)]
        struct Actualizacion {
            public int bytes;
            public IntPtr destino,posicion,tamano,origen,punto;
            public uint color;
            public IntPtr mezcla;
            public uint flags;
            public IntPtr zona;
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UpdateLayeredWindowIndirect(IntPtr ventana,ref Actualizacion datos);
        Actualizacion parcial;
        bool PublicarZona(Point pos,Size size,Rectangle zona,byte alfa){
            if(parcial.posicion==IntPtr.Zero){
                var m=Marshal.AllocHGlobal(44);
                parcial=new Actualizacion{bytes=Marshal.SizeOf(typeof(Actualizacion)),
                    posicion=m,tamano=m+8,origen=dcChat,punto=m+16,mezcla=m+24,flags=2,zona=m+28};
                Marshal.WriteInt64(parcial.punto,0);
            }
            Marshal.WriteInt32(parcial.posicion,0,pos.X);
            Marshal.WriteInt32(parcial.posicion,4,pos.Y);
            Marshal.WriteInt32(parcial.tamano,0,size.Width);
            Marshal.WriteInt32(parcial.tamano,4,size.Height);
            Marshal.WriteInt32(parcial.mezcla,0,(1<<24)|(alfa<<16));
            Marshal.WriteInt32(parcial.zona,0,zona.Left);
            Marshal.WriteInt32(parcial.zona,4,zona.Top);
            Marshal.WriteInt32(parcial.zona,8,zona.Right);
            Marshal.WriteInt32(parcial.zona,12,zona.Bottom);
            return UpdateLayeredWindowIndirect(Handle,ref parcial);
        }
        void CrearCompuesto(){
            var info=new Cabecera{largo=Marshal.SizeOf(typeof(Cabecera)),ancho=Width,alto=-Height,planos=1,bits=32};
            IntPtr datos;
            superficie=CreateDIBSection(IntPtr.Zero,ref info,0,out datos,IntPtr.Zero,0);
            if(superficie==IntPtr.Zero){compuesto=new Bitmap(Width,Height);return;}
            try{
                compuesto=new Bitmap(Width,Height,4*Width,PixelFormat.Format32bppPArgb,datos);
            }catch{
                DeleteObject(superficie);superficie=IntPtr.Zero;
                throw;
            }
        }
        void SoltarCompuesto(){
            if(compuesto!=null){compuesto.Dispose();compuesto=null;}
            if(superficie!=IntPtr.Zero){DeleteObject(superficie);superficie=IntPtr.Zero;}
        }
        readonly List<Sprite> sprites=new List<Sprite>();
        void SoltarCapas(){
            if(parcial.posicion!=IntPtr.Zero){
                Marshal.FreeHGlobal(parcial.posicion);parcial=new Actualizacion();
            }
            if(dcChat!=IntPtr.Zero){DeleteDC(dcChat);dcChat=IntPtr.Zero;}
            if(fondoFijo!=null)fondoFijo.Dispose();
            SoltarCompuesto();
            fondoFijo=null;
            sprites.Clear();visibles.Clear();
            foreach(var ciclo in ciclos.Values)ciclo.Dispose();
            ciclos.Clear();
        }
        void Dibujar(){
            sucio=false;
            Size size=Size;
            if(fondoFijo==null||fondoFijo.Size!=size){
                SoltarCapas();
                fondoFijo=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            }
            sprites.Clear();visibles.Clear();
            using(var g=Graphics.FromImage(fondoFijo))
            using(var font=new Font(app.estilo["familia"],letra,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var pen=new Pen(Color.FromArgb(230,0,0,0),Math.Max(2,letra/7f)){LineJoin=LineJoin.Round}){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(editar)g.Clear(Color.FromArgb(175,63,38,110));
                else g.Clear(mensajes.Count>0 && fondo>0?Color.FromArgb(fondo*255/100,0,0,0):Color.Transparent);
                var lista=editar&&mensajes.Count==0?new List<Mensaje>{ejemplo}:mensajes;
                int y=size.Height-(editar?25:8);
                for(int i=lista.Count-1;i>=0 && y>0;i--){
                    var m=lista[i];
                    var rangos=new List<CharacterRange>();var dibujos=new List<Icono>();
                    string prefijo="";
                    string roles=m.Roles??"";
                    for(int k=0;k<m.Iconos.Length;k++){
                        string id=m.Iconos[k];
                        Icono icono;
                        if(dibujos.Count>=8||!iconos.TryGetValue(id,out icono)||icono==null)continue;
                        if(k<m.RolesIconos.Length && m.RolesIconos[k]!="")
                            roles=roles.Replace("["+m.RolesIconos[k]+"] ","");
                        if(k<m.RolesIconos.Length && m.RolesIconos[k]=="SUB")roles=roles.Replace("[SUB ","[");
                        int huecos=(int)Math.Ceiling(app.N("insignia")/25.0);
                        rangos.Add(new CharacterRange(prefijo.Length,huecos));dibujos.Add(icono);
                        prefijo+=new string('\u00a0',huecos);
                    }
                    int insigniasN=dibujos.Count;
                    string respuesta=app.Si("respuestas")&&!string.IsNullOrEmpty(m.Respuesta)?" → @"+m.Respuesta:"";
                    string nick=prefijo+roles+m.Autor+respuesta+": ";
                    bool destacado=app.Si("menciones")&&(Mencion(m.Texto,app.canal)||Mencion(m.Texto,app.estilo["usuario"]));
                    int fade=Math.Min(segundos,app.N("fundido"));
                    float alpha=editar||fade<=0?1f:(float)Math.Max(0,Math.Min(1,(segundos-(DateTime.UtcNow-m.Hora).TotalSeconds)/fade));
                    int op=(int)(255*alpha);
                    string texto=Preparar(m,nick,rangos,dibujos);
                    var caja=new SizeF(size.Width-18,100000);
                    using(var fmt=StringFormat.GenericTypographic){
                    fmt.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
                    int alto=(int)Math.Ceiling(g.MeasureString(texto,font,caja,fmt).Height)+app.N("margen")+1+Math.Max(0,(Math.Max(app.N("emote"),app.N("insignia"))-100)*letra/100);
                    y-=alto;
                    var rect=new RectangleF(9,y,caja.Width,alto+3);
                    using(var path=new GraphicsPath()){
                        path.AddString(texto,font.FontFamily,(int)FontStyle.Bold,letra,rect,fmt);
                        if(destacado)using(var bg=new SolidBrush(Color.FromArgb(op/2,115,79,180)))g.FillRectangle(bg,rect);
                        if(app.Si("sombra")){
                            var estado=g.Save();g.TranslateTransform(2,2);
                            using(var b=new SolidBrush(Color.FromArgb(op*3/4,Color.Black)))g.FillPath(b,path);
                            g.Restore(estado);
                        }
                        pen.Color=Color.FromArgb(op*9/10,Color.Black);
                        if(app.Si("contorno"))g.DrawPath(pen,path);
                        using(var b=new SolidBrush(Color.FromArgb(op,destacado?Color.Gold:Color.White)))g.FillPath(b,path);
                        Color color=Color.FromArgb(108,232,215);
                        if(System.Text.RegularExpressions.Regex.IsMatch(m.Color??"","^#[a-fA-F0-9]{6}$"))color=ColorTranslator.FromHtml(m.Color);
                        if(color.GetBrightness()<0.45f)color=ControlPaint.Light(color,0.65f);
                        using(var nombre=new GraphicsPath())
                        using(var pincel=new SolidBrush(Color.FromArgb(op,app.Rol(m.Roles??"",color)))){
                            nombre.AddString(nick,font.FontFamily,(int)FontStyle.Bold,letra,rect,fmt);
                            g.FillPath(pincel,nombre);
                            if(!string.IsNullOrEmpty(roles)){
                                using(var insignias=new GraphicsPath()){
                                    insignias.AddString(prefijo+roles,font.FontFamily,(int)FontStyle.Bold,letra,rect,fmt);
                                    using(var oro=new SolidBrush(Color.FromArgb(op,Color.Gold)))g.FillPath(oro,insignias);
                                }
                            }
                        }
                    }
                    if(rangos.Count>0){
                        fmt.SetMeasurableCharacterRanges(rangos.ToArray());
                        var regiones=g.MeasureCharacterRanges(texto,font,rect,fmt);
                        for(int j=0;j<regiones.Length;j++)using(var region=regiones[j]){
                            var hueco=region.GetBounds(g);
                            if(!hueco.IsEmpty && hueco.Bottom>0){
                                var icono=dibujos[j];visibles.Add(icono);
                                var fotograma=icono.imagen;
                                float escala=Math.Min(letra*app.N(j<insigniasN?"insignia":"emote")/100f/fotograma.Height,hueco.Width/fotograma.Width);
                                var destino=Rectangle.Round(new RectangleF(hueco.X,hueco.Y+(hueco.Height-fotograma.Height*escala)/2,fotograma.Width*escala,fotograma.Height*escala));
                                if(icono.Animado && alpha>=1)sprites.Add(new Sprite{icono=icono,rect=destino});
                                else if(alpha>=1)g.DrawImage(fotograma,destino);
                                else using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                                    attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix33=alpha});
                                    g.DrawImage(icono.Actual,destino,0,0,fotograma.Width,fotograma.Height,GraphicsUnit.Pixel,attr);
                                }
                            }
                        }
                    }
                    }
                }
                if(editar){
                    using(var trazo=new Pen(Color.FromArgb(230,235,223,255),2)){
                        g.DrawRectangle(trazo,1,1,size.Width-2,size.Height-2);
                        for(int d=7;d<=19;d+=6)g.DrawLine(trazo,size.Width-d-3,size.Height-5,size.Width-5,size.Height-d-3);
                    }
                }
            }
            PrepararCiclos();
            Componer(true);
        }
        void Fotograma(){Componer(false);}
        void Componer(bool completo){
            if(fondoFijo==null||fondoFijo.Size!=Size){Dibujar();return;}
            repintados++;
            Rectangle zona=Rectangle.Empty;
            Bitmap bmp=fondoFijo;
            if(sprites.Count>0){
                if(compuesto==null){CrearCompuesto();completo=true;}
                if(!completo){
                    foreach(var sprite in sprites)if(sprite.mostrado!=sprite.icono.Paso){
                        var r=Rectangle.Inflate(sprite.rect,2,2);
                        zona=zona.IsEmpty?r:Rectangle.Union(zona,r);
                    }
                    zona.Intersect(new Rectangle(Point.Empty,Size));
                    if(zona.Width<=0||zona.Height<=0)return;
                    completo=(long)zona.Width*zona.Height>=(long)Width*Height/2;
                }
                using(var g=Graphics.FromImage(compuesto)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    // Recortar también los GIF solapados para no duplicar su alfa.
                    if(!completo)g.SetClip(zona);
                    g.DrawImageUnscaled(fondoFijo,0,0);
                    g.CompositingMode=CompositingMode.SourceOver;
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    foreach(var sprite in sprites){
                        if(!completo && !zona.IntersectsWith(sprite.rect))continue;
                        if(sprite.ciclo!=null)g.DrawImageUnscaled(sprite.ciclo.Obtener(sprite.icono),sprite.rect.Location);
                        else g.DrawImage(sprite.icono.Actual,sprite.rect);
                        sprite.mostrado=sprite.icono.Paso;
                    }
                }
                bmp=compuesto;
            }else SoltarCompuesto();
            Size size=Size;var area=Screen.FromPoint(Location).WorkingArea;
            var pos=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-size.Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-size.Height)));
            if(dcChat==IntPtr.Zero)dcChat=CreateCompatibleDC(IntPtr.Zero);
            var dc=dcChat;
            {
                var img=superficie!=IntPtr.Zero?superficie:bmp.GetHbitmap(Color.FromArgb(0));
                var old=SelectObject(dc,img);
                try{
                    var zero=Point.Empty;var blend=new Blend{alpha=app.Alfa("opacidad"),format=1};
                    if(completo || zona.IsEmpty || !PublicarZona(pos,size,zona,blend.alpha))
                        UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref zero,0,ref blend,2);
                }finally{SelectObject(dc,old);if(superficie==IntPtr.Zero)DeleteObject(img);}
            }
        }
    }
}
