using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Mirador : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential)] struct Blend {public byte op,flags,alpha,format;}
    [STAThread] static void Main() {
        SetProcessDPIAware();
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        using(var mutex = new System.Threading.Mutex(false,@"Local\MiradorTwitch")) {
            if(!mutex.WaitOne(0)) {MessageBox.Show("Mirador ya está abierto. Busca el ojo violeta junto al reloj.","Mirador");return;}
            Application.Run(new Mirador());
        }
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr orden,int x,int y,int w,int alto,uint flags);
    readonly Timer capas=new Timer{Interval=250};
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int tipo);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Estilos(IntPtr h,int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    static void MantenerEncima(Form f,IntPtr frente){
        if(f==null || f.IsDisposed || !f.Visible || frente==f.Handle)return;
        // HWND_TOP coloca una ventana ya TOPMOST delante de las demás de su grupo.
        const uint sinActivar=0x0013;
        if((Estilos(f.Handle,-20)&8)==0)
            SetWindowPos(f.Handle,new IntPtr(-1),0,0,0,0,sinActivar);
        if((Estilos(frente,-20)&8)==0)return;
        IntPtr otra=f.Handle;
        for(int i=0;i<256;i++){
            otra=GetWindow(otra,3);
            if(otra==IntPtr.Zero)break;
            if(otra==frente){
                SetWindowPos(f.Handle,IntPtr.Zero,0,0,0,0,sinActivar);
                break;
            }
        }
    }
    void RevisarCapas(){
        var actual=GetForegroundWindow();
        if(actual==IntPtr.Zero || editar || ajustesChat!=null)return;
        uint propio,externo;
        GetWindowThreadProcessId(Handle,out propio);GetWindowThreadProcessId(actual,out externo);
        if(propio==externo)return;
        MantenerEncima(chat,actual);MantenerEncima(this,actual);
    }
    // Windows puede enviar la rueda a la ventana activa o a la que está bajo el cursor.
    sealed class Rueda : IMessageFilter {
        readonly Form ventana;
        readonly NumericUpDown control;
        public Rueda(Form v,NumericUpDown c){ventana=v;control=c;}
        public bool PreFilterMessage(ref Message msg){
            if(msg.Msg!=0x20A || !ventana.Visible || !ventana.Bounds.Contains(Cursor.Position))return false;
            int paso=Math.Sign((short)(msg.WParam.ToInt64()>>16));
            control.Value=Math.Min(control.Maximum,Math.Max(control.Minimum,control.Value+paso));
            return true;
        }
    }
    static void VincularRueda(Form ajustes,Form ventana,NumericUpDown control){
        var filtro=new Rueda(ventana,control);
        Application.AddMessageFilter(filtro);
        ajustes.FormClosed+=(s,e)=>Application.RemoveMessageFilter(filtro);
    }
    readonly RegistryKey cfg=Registry.CurrentUser.CreateSubKey(@"Software\MiradorTwitch");
    readonly NotifyIcon tray=new NotifyIcon();
    const int MinSegundos=5, MaxSegundos=3600, Predeterminado=30;
    int intervaloMs;
    System.Threading.CancellationTokenSource sondeo;
    readonly System.Collections.Generic.List<string> historial=new System.Collections.Generic.List<string>();
    string diagnostico="Esperando la primera consulta…";
    string canal,valor="…";
    int pixels;
    Color tinta;
    bool editar,arrastre;
    Point inicio;
    Form ajustes;
    protected override CreateParams CreateParams {
        get { var p=base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x08000000 | (editar?0:0x20); return p; }
    }
    protected override bool ShowWithoutActivation { get {return true;} }
    public Mirador() {
        Text="Mirador"; FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
        StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
        Location=new Point((int)cfg.GetValue("X",32),(int)cfg.GetValue("Y",72));
        canal=Canal.Nombre((string)cfg.GetValue("Canal",""));
        object intervalo=cfg.GetValue("IntervaloSegundos",Predeterminado);
        int segundos=intervalo is int ? (int)intervalo : Predeterminado;
        intervaloMs=1000*Math.Max(MinSegundos,Math.Min(MaxSegundos,segundos));
        pixels=Math.Max(18,Math.Min(96,(int)cfg.GetValue("Tamano",36)));
        tinta=Color.FromArgb((int)cfg.GetValue("Color",Color.White.ToArgb()));
        var menu=new ContextMenuStrip();
        MenuPerfiles(menu);
        menu.Items.Add("Chat de Twitch…",null,(s,e)=>AjustarChat());
        menu.Items.Add("Micrófono de OBS…",null,(s,e)=>ConfigurarObs());
        menu.Items.Add("Conectar Twitch…",null,(s,e)=>Conectar());
        mantenimiento.Tick+=async(s,e)=>await twitch.Mantener();
        mantenimiento.Start();
        menu.Items.Add("Diagnóstico",null,(s,e)=>Diagnostico());
        menu.Items.Add("Configurar y mover…",null,(s,e)=>Configurar());
        menu.Items.Add("Restablecer posición",null,(s,e)=>{Location=new Point(32,72);Guardar();});
        menu.Items.Add("Salir",null,(s,e)=>Close());
        tray.ContextMenuStrip=menu; tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.DoubleClick+=(s,e)=>Configurar(); tray.Visible=true;
        Shown+=(s,e)=>{
            SetWindowDisplayAffinity(Handle,0x11);
            RegisterHotKey(Handle,1,0x4003,(uint)Keys.F9);
            AtajosPerfiles();
            RegisterHotKey(Handle,2,0x4003,(uint)Keys.F10);
            capas.Tick+=(sender,args)=>RevisarCapas();capas.Start();
            IniciarObs();ArrancarChat();
            if(canal=="") Configurar(); else Actualizar();
        };
        FormClosed+=(s,e)=>{if(lector!=null)lector.Cancel();if(ajustesChat!=null)ajustesChat.Close();if(chat!=null)chat.Close();if(escucha!=null)escucha.Cancel();if(ajustesObs!=null)ajustesObs.Close();mantenimiento.Dispose();if(conexion!=null)conexion.Close();if(sondeo!=null)sondeo.Cancel();capas.Dispose();for(int i=1;i<=TotalPerfiles;i++)UnregisterHotKey(Handle,10+i);UnregisterHotKey(Handle,2);UnregisterHotKey(Handle,1);tray.Dispose();cfg.Dispose();};
        MouseDown+=(s,e)=>{if(editar && e.Button==MouseButtons.Left){inicio=e.Location;arrastre=true;Capture=true;}};
        MouseMove+=(s,e)=>{if(arrastre && editar)Location=new Point(Left+e.X-inicio.X,Top+e.Y-inicio.Y);};
        MouseUp+=(s,e)=>{arrastre=false;Capture=false;};
        MouseCaptureChanged+=(s,e)=>{if(!Capture)arrastre=false;};
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312){
            int id=m.WParam.ToInt32();if(id>=11 && id<=10+TotalPerfiles){CambiarPerfil(id-10);return;}
            bool esChat=m.WParam.ToInt32()==2;
            Form dialogo=esChat?ajustesChat:ajustes;
            if(dialogo!=null && dialogo.AcceptButton!=null)dialogo.AcceptButton.PerformClick();
            else if(esChat)AjustarChat();else Configurar();
            return;
        }
        base.WndProc(ref m);
    }
    Form panel;
    string dibujado="Pendiente",desde="—";
    DateTime ultima;
    int consultas;
    void Diagnostico(){
        if(panel!=null){panel.Activate();return;}
        var f=panel=new Form{Text="Mirador 1.9 · Diagnóstico en directo",Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterScreen,TopMost=true,Icon=tray.Icon,ClientSize=new Size(490,524),
            BackColor=Color.FromArgb(26,24,36),ForeColor=Color.White};
        var resumen=new Label{Dock=DockStyle.Fill,Padding=new Padding(18),AutoEllipsis=true};
        var copiar=new Button{Dock=DockStyle.Bottom,Height=40,Text="Copiar diagnóstico",FlatStyle=FlatStyle.Flat};
        copiar.Click+=(s,e)=>{try{Clipboard.SetText(resumen.Text);copiar.Text="Copiado";}catch(ExternalException){copiar.Text="Volver a intentar";}};
        f.Controls.Add(resumen);f.Controls.Add(copiar);
        Action mostrar=()=>{
            int edad=(int)Math.Max(0,(DateTime.Now-ultima).TotalSeconds);
            resumen.Text="Canal · "+canal+"     |     Consultas terminadas · "+consultas+
                "\r\n"+diagnostico+"\r\nÚltima respuesta · "+(consultas==0?"pendiente":"hace "+edad+" s")+
                "\r\nValor recibido desde · "+desde+"\r\nSuperposición · "+dibujado+"\r\nOBS · "+fuente+" "+estadoObs+"\r\nChat · "+estadoChat+
                "\r\n\r\nInicio → fin                     Fuente y resultado\r\n"+string.Join("\r\n",historial);
        };
        var reloj=new Timer{Interval=500};
        reloj.Tick+=(s,e)=>mostrar();
        f.FormClosed+=(s,e)=>{reloj.Dispose();panel=null;};
        f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
        mostrar();f.Show();reloj.Start();
    }
    void Actualizar() {
        if(sondeo!=null)sondeo.Cancel();
        sondeo=new System.Threading.CancellationTokenSource();
        var token=sondeo.Token;
        string nombre=canal;
        int periodo=intervaloMs;
        historial.Clear();consultas=0;desde="—";diagnostico="Consultando…";
        var ui=System.Threading.SynchronizationContext.Current;
        System.Threading.Tasks.Task.Run(()=>Sondeo.Ejecutar(periodo,token,
            ct=>Canal.Consultar(nombre,ct,twitch),
            (inicio,lectura)=>{
                DateTime fin=DateTime.Now;
                ui.Post(_=>{
                    if(token.IsCancellationRequested || IsDisposed)return;
                    if(consultas==0 || valor!=lectura.Item1)desde=fin.ToString("HH:mm:ss");
                    consultas++;ultima=fin;
                    valor=lectura.Item1;
                    string fuente=lectura.Item2.StartsWith("Twitch Helix")?"Twitch Helix":valor=="?"?"Error":lectura.Item2.Contains("IVR ·")?"IVR":"DecAPI";
                    diagnostico="Intervalo de "+periodo/1000+" s\n"+lectura.Item2;
                    historial.Insert(0,inicio.ToString("HH:mm:ss")+" → "+fin.ToString("HH:mm:ss")+"     "+fuente+"   "+valor);
                    if(historial.Count>8)historial.RemoveAt(8);
                    tray.Text="Mirador · "+nombre+" · "+(valor=="?"?"Ver diagnóstico":valor=="—"?"Sin directo":valor);
                    Pintar();
                },null);
            }));
    }
    void Guardar(){
        cfg.SetValue("X",Left);cfg.SetValue("Y",Top);cfg.SetValue("Canal",canal);
        cfg.SetValue("Tamano",pixels);cfg.SetValue("Color",tinta.ToArgb());GuardarPerfil();
    }
    void Configurar() {
        if(ajustes!=null){ajustes.Activate();return;}
        editar=true; UpdateStyles(); Cursor=Cursors.SizeAll; Pintar();
        var f=ajustes=new Form{Text="Mirador 1.9   ·   "+NombrePerfil(perfil),Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,TopMost=true,Icon=tray.Icon,ClientSize=new Size(400,392),
            BackColor=Color.FromArgb(26,24,36),ForeColor=Color.White};
        f.Controls.Add(new Label{Text="Canal de Twitch",Left=20,Top=17,AutoSize=true});
        var nombre=new TextBox{Text=canal,Left=20,Top=43,Width=360};
        f.Controls.Add(nombre);
        var tam=new NumericUpDown{Minimum=18,Maximum=96,Value=pixels,Left=20,Top=87,Width=72};
        tam.ValueChanged+=(s,e)=>{pixels=(int)tam.Value;Pintar();};
        f.Controls.Add(tam);VincularRueda(f,this,tam);
        f.Controls.Add(new Label{Text="px",Left=97,Top=90,AutoSize=true});
        var color=new Button{Text="Color del número",Left=201,Top=82,Width=179,Height=34,FlatStyle=FlatStyle.Flat,ForeColor=tinta,BackColor=tinta.GetBrightness()<0.45?Color.White:f.BackColor};
        color.Click+=(s,e)=>{using(var d=new ColorDialog{Color=tinta,FullOpen=true})if(d.ShowDialog(f)==DialogResult.OK){
            tinta=color.ForeColor=d.Color;color.BackColor=tinta.GetBrightness()<0.45?Color.White:f.BackColor;Pintar();}};
        f.Controls.Add(color);
        f.Controls.Add(new Label{Text="Actualizar cada",Left=20,Top=137,AutoSize=true});
        var intervalo=new NumericUpDown{Minimum=MinSegundos,Maximum=MaxSegundos,
            Value=intervaloMs/1000,Left=201,Top=134,Width=82};
        f.Controls.Add(intervalo);
        f.Controls.Add(new Label{Text="segundos",Left=292,Top=137,AutoSize=true});
        var conectar=new Button{Text="Conectar Twitch…",Left=20,Top=177,Width=175,Height=37,FlatStyle=FlatStyle.Flat};
        var micro=new Button{Text="Micrófono de OBS…",Left=205,Top=177,Width=175,Height=37,FlatStyle=FlatStyle.Flat};
        micro.Click+=(s,e)=>ConfigurarObs();f.Controls.Add(micro);
        var btnChat=new Button{Text="Chat de Twitch   ·   Ctrl + Alt + F10",Left=20,Top=223,Width=360,Height=37,FlatStyle=FlatStyle.Flat};
        btnChat.Click+=(s,e)=>AjustarChat();f.Controls.Add(btnChat);
        conectar.Click+=(s,e)=>Conectar();f.Controls.Add(conectar);
        f.Controls.Add(new Label{Text="Arrastra el contador. Rueda para cambiar la letra.\nCtrl + Alt + F9 para editar o bloquear.",Left=20,Top=276,Width=370,Height=51});
        var ok=new Button{Text="Guardar y bloquear",Left=20,Top=334,Width=360,Height=40,BackColor=Color.FromArgb(108,65,215),FlatStyle=FlatStyle.Flat};
        ok.FlatAppearance.BorderSize=0;f.Controls.Add(ok);f.AcceptButton=ok;
        bool guardar=false;
        ok.Click+=(s,e)=>{if(Canal.Nombre(nombre.Text)==""){MessageBox.Show(f,"Introduce el nombre del canal de Twitch.","Mirador");return;} guardar=true;f.Close();};
        var pos=Location;int px=pixels;Color old=tinta;
        f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
        f.FormClosed+=(s,e)=>{
            if(IsDisposed || Disposing)return;
            if(guardar){
                int previo=intervaloMs;
                intervaloMs=(int)intervalo.Value*1000;
                cfg.SetValue("IntervaloSegundos",intervaloMs/1000);
                string anterior=canal;
                canal=Canal.Nombre(nombre.Text);Guardar();
                if(anterior!=canal){if(ajustesChat!=null)ajustesChat.Close();ArrancarChat();}
                if(anterior!=canal || previo!=intervaloMs || sondeo==null){valor="…";diagnostico="Consultando…";Actualizar();}
            } else {pixels=px;tinta=old;Location=pos;}
            ajustes=null;
            if(canal==""){Close();return;}
            editar=arrastre=false; Cursor=Cursors.Default; UpdateStyles();Pintar();
        };
        f.Show();nombre.SelectAll();nombre.Focus();
    }
    void Pintar() {
        using(var path=new GraphicsPath())
        using(var tipo=new Font("Segoe UI",pixels,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var font=tipo.FontFamily){
            string texto=editar && canal==""?"123":valor;
            path.AddString(texto,font,(int)FontStyle.Bold,pixels,Point.Empty,StringFormat.GenericTypographic);
            var box=path.GetBounds();
            int ancho=(int)Math.Ceiling(box.Width)+20;
            var size=new Size(ancho+(fuente==""?0:5*pixels+2),pixels+18);
            using(var mat=new Matrix()){
                mat.Translate(10-box.X,(size.Height-box.Height)/2-box.Y);path.Transform(mat);
            }
            var area=Screen.FromPoint(Location).WorkingArea;
            var pos=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-size.Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-size.Height)));
            using(var bmp=new Bitmap(size.Width,size.Height)){
                using(var g=Graphics.FromImage(bmp))
                using(var pen=new Pen(tinta.GetBrightness()<0.35?Color.White:Color.Black,Math.Max(3,pixels/9f)){LineJoin=LineJoin.Round})
                using(var brush=new SolidBrush(tinta)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    if(editar)g.Clear(Color.FromArgb(215,80,54,151));
                    g.DrawPath(pen,path);g.FillPath(brush,path);
                    if(fuente!="")DibujarMicro(g,ancho-2,9);
                }
                var dc=CreateCompatibleDC(IntPtr.Zero);
                var img=bmp.GetHbitmap(Color.FromArgb(0));
                var old=SelectObject(dc,img);
                var zero=Point.Empty;var blend=new Blend{alpha=255,format=1};
                bool ok=UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref zero,0,ref blend,2);
                dibujado=ok?texto+" a las "+DateTime.Now.ToString("HH:mm:ss"):"Error de Windows "+Marshal.GetLastWin32Error();
                SelectObject(dc,old);DeleteObject(img);DeleteDC(dc);
            }
        }
    }
}
