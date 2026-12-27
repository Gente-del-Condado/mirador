using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

partial class Mirador {
    static readonly List<string[]> esquema=Esquema();
    static List<string[]> Esquema(string recurso="opciones.txt"){
        var lista=new List<string[]>();
        using(var r=new StreamReader(typeof(Mirador).Assembly.GetManifestResourceStream(recurso))){
            string linea;
            while((linea=r.ReadLine())!=null)lista.Add(linea.Split('|'));
        }
        return lista;
    }
    readonly Dictionary<string,string> estilo=new Dictionary<string,string>();
    int N(string k){return int.Parse(estilo[k]);}
    bool Si(string k){return estilo[k]=="1";}
    byte Alfa(string k){return (byte)(255*N(k)/100);}
    void LeerEstilo(){
        foreach(var a in esquema)estilo[a[1]]=Convert.ToString(cfg.GetValue(a[1],a[3]));
    }
    void AjustarBorde(Form w){
        if(!Si("iman"))return;
        var r=Screen.FromControl(w).WorkingArea;
        if(Math.Abs(w.Left-r.Left)<=14)w.Left=r.Left;
        else if(Math.Abs(w.Right-r.Right)<=14)w.Left=r.Right-w.Width;
        if(Math.Abs(w.Top-r.Top)<=14)w.Top=r.Top;
        else if(Math.Abs(w.Bottom-r.Bottom)<=14)w.Top=r.Bottom-w.Height;
    }
    Color Rol(string roles,Color color){
        if(!Si("roles"))return color;
        string k=roles.Contains("[MOD")?"modcolor":roles.Contains("[VIP")?"vipcolor":roles.Contains("[SUB")?"subcolor":null;
        return k==null?color:ColorTranslator.FromHtml(estilo[k]);
    }
    static bool Mencion(string texto,string nombre){
        return nombre!="" && System.Text.RegularExpressions.Regex.IsMatch(texto,@"(?<!\w)@?"+System.Text.RegularExpressions.Regex.Escape(nombre)+@"(?!\w)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
    static readonly Color fondoPanel=Color.FromArgb(22,24,36), campoPanel=Color.FromArgb(40,44,63), acento=Color.FromArgb(103,77,212);
    static Button Boton(string nombre,Action accion){
        var b=new Button{Text=nombre,Width=340,Height=37,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=campoPanel,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        b.Click+=(s,e)=>accion();return b;
    }
    static void Fila(FlowLayoutPanel p,string nombre,Control c){
        var fila=new Panel{Width=390,Height=36};
        fila.Controls.Add(new Label{Text=nombre,Width=231,Height=30,TextAlign=ContentAlignment.MiddleLeft});
        c.Left=234;c.Width=150;c.Top=2;c.BackColor=campoPanel;c.ForeColor=Color.White;
        fila.Controls.Add(c);p.Controls.Add(fila);
    }
    static NumericUpDown Numero(int min,int max,int valor){
        return new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,valor))};
    }
    void Opciones(Dictionary<string,FlowLayoutPanel> paginas,Action vista){
        foreach(var a in esquema){
            string clave=a[1],titulo=a[2],valor=estilo[clave];
            var p=paginas[a[0]];
            if(clave=="rendimiento"){
                var modos=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
                modos.Items.AddRange(new object[]{"Calidad original","Automático","Equilibrado · 30 FPS","Competitivo · 20 FPS","Ahorro · 10 FPS"});
                modos.DropDownWidth=235;
                modos.SelectedIndex=N(clave);
                modos.SelectedIndexChanged+=(s,e)=>{estilo[clave]=modos.SelectedIndex.ToString();vista();};
                Fila(p,titulo,modos);
            }else if(a.Length==6 && a[5]=="1"){
                var c=new CheckBox{Checked=valor=="1",Text=titulo,Width=380,Height=30};
                c.CheckedChanged+=(s,e)=>{estilo[clave]=c.Checked?"1":"0";vista();};
                p.Controls.Add(c);
            }else if(a.Length==6){
                var n=Numero(int.Parse(a[4]),int.Parse(a[5]),N(clave));
                n.ValueChanged+=(s,e)=>{estilo[clave]=n.Value.ToString();vista();};
                Fila(p,titulo,n);
            }else if(a[3].StartsWith("#")){
                var b=new Button{FlatStyle=FlatStyle.Flat,Height=31,Text=valor};
                Fila(p,titulo,b);b.ForeColor=ColorTranslator.FromHtml(valor);
                b.Click+=(s,e)=>{using(var dlg=new ColorDialog{Color=b.ForeColor,FullOpen=true}){
                    if(dlg.ShowDialog(ajustes)!=DialogResult.OK)return;
                    b.ForeColor=dlg.Color;b.Text=estilo[clave]="#"+(dlg.Color.ToArgb()&0xffffff).ToString("X6");vista();
                }};
            }else{
                var t=new TextBox{MaxLength=64,Text=valor};
                t.TextChanged+=(s,e)=>{estilo[clave]=t.Text;vista();};
                Fila(p,titulo,t);
            }
        }
    }
    bool detectarJuegos;
    uint ultimoPid;
    string juegoActual="";
    static string Normalizar(string t){
        t=t.Trim().ToLowerInvariant();
        return t.EndsWith(".exe")?t.Substring(0,t.Length-4):t;
    }
    void DetectarJuego(uint pid){
        if(editar||ajustesChat!=null||ajustesObs!=null||nombrando)return;
        if(pid==0)return;
        if(pid==ultimoPid)return;
        string nombre;
        try{
            using(var app=System.Diagnostics.Process.GetProcessById((int)pid))
                nombre=Normalizar(app.ProcessName);
        }catch(ArgumentException){return;}catch(InvalidOperationException){return;}catch(System.ComponentModel.Win32Exception){return;}
        ultimoPid=pid;
        if(nombre==""||nombre=="mirador"||nombre==juegoActual)return;
        juegoActual=nombre;
        int target=(int)cfg.GetValue("Escritorio",0);
        for(int i=1;i<=5;i++)
            if(((string)cfg.GetValue("Juego"+i,"")).Split(',').Any(x=>Normalizar(x)==nombre)){target=i;break;}
        if(target>=1&&target<=5)CambiarPerfil(target);
    }
    Action Juegos(FlowLayoutPanel p){
        var activo=new CheckBox{Text="Detectar el juego en primer plano",Checked=detectarJuegos,Width=370,Height=34};
        p.Controls.Add(activo);
        var reglas=new List<TextBox>();
        for(int i=1;i<=5;i++){
            var w=new TextBox{MaxLength=200,Text=(string)cfg.GetValue("Juego"+i,"")};
            reglas.Add(w);Fila(p,i+" · "+NombrePerfil(i),w);
        }
        var otro=Numero(0,5,(int)cfg.GetValue("Escritorio",0));
        Fila(p,"Otros · 0 conserva el perfil",otro);
        p.Controls.Add(new Label{Text="Usa nombres de proceso separados por comas. Ejemplo: cs2.exe, Minecraft",Width=375,Height=52});
        return ()=>{
            cfg.SetValue("Automatico",activo.Checked?1:0);
            cfg.SetValue("Escritorio",(int)otro.Value);
            for(int i=1;i<=5;i++)cfg.SetValue("Juego"+i,reglas[i-1].Text);
            ultimoPid=0;juegoActual="";detectarJuegos=activo.Checked;
        };
    }
    static readonly List<string[]> basicos=Esquema("perfil.txt");
    Dictionary<string,string> Exportar(){
        var datos=new Dictionary<string,string>{{"formato","mirador-2"},{"nombre",NombrePerfil(perfil)}};
        foreach(var a in basicos){
            object v=cfg.GetValue(a[0]);
            datos[a[1]]=v==null?a[2]:a[0]=="Color"?"#"+((int)v&0xffffff).ToString("X6"):v.ToString();
        }
        foreach(var a in esquema)datos[a[1]]=Convert.ToString(cfg.GetValue(a[1],a[3]));
        return datos;
    }
    static void Validar(Dictionary<string,string> datos){
        if(!datos.ContainsKey("rendimiento"))datos["rendimiento"]="0";
        if(datos["formato"]!="mirador-2"||datos["nombre"].Length>32)throw new InvalidDataException();
        foreach(var a in basicos.Concat(esquema.Select(e=>e.Where((x,i)=>i!=2).ToArray()))){
            string v=datos[a[1]];
            if(v==null||v.Length>200||v.Any(char.IsControl))throw new InvalidDataException();
            if(a.Length==5){
                int n;
                if(!int.TryParse(v,out n)||n<int.Parse(a[3])||n>int.Parse(a[4]))throw new InvalidDataException();
            }else if(a[2].StartsWith("#")&&!System.Text.RegularExpressions.Regex.IsMatch(v,"^#[a-fA-F0-9]{6}$"))throw new InvalidDataException();
        }
    }
    void ArchivoPerfil(bool importar){
        using(FileDialog d=importar?(FileDialog)new OpenFileDialog():new SaveFileDialog{FileName="Mirador-"+perfil+".json"}){
            d.Filter="Perfil de Mirador|*.json";
            if(d.ShowDialog(ajustes)!=DialogResult.OK)return;
            try{
                var json=new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Dictionary<string,string>),
                    new System.Runtime.Serialization.Json.DataContractJsonSerializerSettings{UseSimpleDictionaryFormat=true});
                if(!importar){
                    using(var f=File.Create(d.FileName))json.WriteObject(f,Exportar());
                    return;
                }
                Dictionary<string,string> datos;
                using(var f=File.OpenRead(d.FileName)){
                    if(f.Length>65536)throw new InvalidDataException();
                    datos=(Dictionary<string,string>)json.ReadObject(f);
                }
                Validar(datos);
                if(canal==""||ajustesChat!=null||ajustesObs!=null){
                    MessageBox.Show("Guarda el canal y cierra los ajustes secundarios antes de importar.");return;
                }
                if(MessageBox.Show(ajustes,"¿Reemplazar "+NombrePerfil(perfil)+" con el perfil importado?","Mirador",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                ajustes.Close();
                foreach(var a in basicos){
                    string v=datos[a[1]];
                    if(a[0]=="Color")cfg.SetValue(a[0],ColorTranslator.FromHtml(v).ToArgb());
                    else if(a.Length==5)cfg.SetValue(a[0],int.Parse(v));
                    else cfg.SetValue(a[0],v);
                }
                foreach(var a in esquema)cfg.SetValue(a[1],datos[a[1]]);
                using(var p=Perfil(perfil))p.SetValue("Nombre",datos["nombre"]);
                GuardarPerfil();AplicarPerfil();Configurar();
            }catch(Exception){MessageBox.Show("No se pudo procesar el archivo de perfil. Comprueba el formato y los permisos.");}
        }
    }
    const string RutaInicio=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool Inicio(){
        using(var k=Registry.CurrentUser.OpenSubKey(RutaInicio))return k!=null&&k.GetValue("Mirador")!=null;
    }
    void Inicio(bool activo){
        try{
            using(var k=Registry.CurrentUser.CreateSubKey(RutaInicio)){
                if(activo)k.SetValue("Mirador","\""+Application.ExecutablePath+"\"");
                else k.DeleteValue("Mirador",false);
            }
        }catch(Exception){MessageBox.Show("No se pudo cambiar el inicio de Mirador.");}
    }
    string resultado="";
    async void Buscar(bool descarga){
        resultado="Consultando GitHub…";
        resultado=await Servicios.Comprobar(descarga,true);
        if(!IsDisposed&&ajustes==null && (resultado.StartsWith("Disponible")||resultado.StartsWith("Descarga")))
            tray.ShowBalloonTip(5000,"Mirador",resultado,ToolTipIcon.Info);
    }
    static Label Nota(string texto,int alto){
        return new Label{Text=texto,Height=alto,Width=375,ForeColor=Color.FromArgb(188,196,222),UseMnemonic=false};
    }
    Action seccionChat;
    void Configurar(){
        if(ajustes!=null){ajustes.Activate();return;}
        if(ajustesChat!=null){ajustesChat.Activate();return;}
        var pos=Location;int px=pixels;Color old=tinta;
        editar=true;UpdateStyles();Cursor=Cursors.SizeAll;Pintar();
        var f=ajustes=new Form{Text="Mirador 2.5   ·   "+NombrePerfil(perfil),Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterScreen,TopMost=true,Icon=tray.Icon,ClientSize=new Size(678,580),
            AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,
            BackColor=fondoPanel,ForeColor=Color.White};
        var barra=new FlowLayoutPanel{Dock=DockStyle.Left,Width=188,Padding=new Padding(10,15,0,0),BackColor=Color.FromArgb(16,18,29),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
        barra.Controls.Add(new Label{Text="  Mirador",Font=new Font("Segoe UI",18,FontStyle.Bold),Width=160,Height=46});
        barra.Controls.Add(new Label{Text="    "+Servicios.VersionActual+"   /   PERFIL "+perfil,ForeColor=Color.FromArgb(168,155,255),Width=160,Height=38});
        var cuerpo=new Panel{Dock=DockStyle.Fill};
        var pie=new Panel{Height=69,Dock=DockStyle.Bottom,Padding=new Padding(20,8,20,16)};
        f.Controls.Add(cuerpo);f.Controls.Add(pie);f.Controls.Add(barra);
        var paginas=new Dictionary<string,FlowLayoutPanel>();
        var botones=new Dictionary<string,Button>();
        Action<string> ir=titulo=>{
            foreach(var par in paginas){
                par.Value.Visible=par.Key==titulo;
                botones[par.Key].BackColor=par.Key==titulo?acento:barra.BackColor;
            }
        };
        foreach(string titulo in new[]{"General","Superposición","Chat","Twitch","OBS","Perfiles","Atajos","Diagnóstico"}){
            var p=paginas[titulo]=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(23,16,6,12),Visible=false,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown};
            p.Controls.Add(new Label{Text=titulo,Font=new Font("Segoe UI",17,FontStyle.Bold),Height=49,Width=390});
            cuerpo.Controls.Add(p);
            var b=botones[titulo]=Boton("  "+titulo,()=>ir(titulo));b.Width=158;b.Height=41;b.TextAlign=ContentAlignment.MiddleLeft;
            barra.Controls.Add(b);
        }
        seccionChat=()=>ir("Chat");
        var general=paginas["General"];var overlay=paginas["Superposición"];var c=paginas["Chat"];
        var nombre=new TextBox{Text=canal,MaxLength=100};
        var intervalo=Numero(5,3600,intervaloMs/1000);
        Fila(general,"Canal de Twitch",nombre);Fila(general,"Actualizar cada (s)",intervalo);
        general.Controls.Add(Nota("Vista previa en el escritorio. Arrastra las ventanas violetas y usa la rueda para ajustar la letra.",63));
        var inicio=new CheckBox{Checked=Inicio(),Text="Iniciar con Windows",Width=375,Height=30};
        var buscar=new CheckBox{Checked=(int)cfg.GetValue("BuscarVersion",0)==1,Text="Consultar GitHub al iniciar",Width=375,Height=30};
        var bajar=new CheckBox{Checked=(int)cfg.GetValue("BajarVersion",0)==1,Text="Descargar el paquete y verificar SHA-256",Width=375,Height=30};
        var version=Nota(resultado,98);
        general.Controls.AddRange(new Control[]{inicio,buscar,bajar,Boton("Buscar actualización",()=>Buscar(bajar.Checked)),version});
        var tam=Numero(18,96,pixels);
        tam.ValueChanged+=(s,e)=>{pixels=(int)tam.Value;Pintar();};
        Fila(overlay,"Tamaño del número",tam);VincularRueda(f,this,tam);
        var color=Boton("Color del contador",()=>{});
        color.ForeColor=tinta;color.Click+=(s,e)=>{using(var dlg=new ColorDialog{Color=tinta,FullOpen=true}){
            if(dlg.ShowDialog(f)==DialogResult.OK){color.ForeColor=tinta=dlg.Color;Pintar();}
        }};
        overlay.Controls.Add(color);
        var vista=chat??new PantallaChat(this);
        var original=vista.Location;
        vista.Edicion(true);
        var activo=new CheckBox{Text="Mostrar chat de Twitch",Width=360,Height=32,Checked=chat!=null};
        c.Controls.Add(activo);
        var ancho=Numero(180,1920,vista.Width);var alto=Numero(90,1440,vista.Height);
        var letra=Numero(12,48,vista.letra);var tiempo=Numero(0,3600,vista.segundos);var fondo=Numero(0,100,vista.fondo);
        Fila(c,"Ancho",ancho);Fila(c,"Alto",alto);Fila(c,"Letra",letra);Fila(c,"Ocultar tras (s) · 0 conserva",tiempo);Fila(c,"Fondo negro (%)",fondo);
        VincularRueda(f,vista,letra);
        Action mostrar=()=>{
            vista.Size=new Size((int)ancho.Value,(int)alto.Value);
            vista.letra=(int)letra.Value;vista.segundos=(int)tiempo.Value;vista.fondo=(int)fondo.Value;
            vista.Visible=activo.Checked;vista.sucio=true;Pintar();
        };
        foreach(var n in new[]{ancho,alto,letra,tiempo,fondo})n.ValueChanged+=(s,e)=>mostrar();
        activo.CheckedChanged+=(s,e)=>mostrar();
        vista.redimensionar=(w,h)=>{ancho.Value=Math.Max(180,Math.Min(1920,w));alto.Value=Math.Max(90,Math.Min(1440,h));};
        var auth=Nota("",65);var obs=Nota("",63);var log=Nota("",172);
        paginas["Twitch"].Controls.AddRange(new Control[]{auth,Boton("Gestionar sesión de Twitch",Conectar)});
        paginas["OBS"].Controls.AddRange(new Control[]{obs,Boton("Configurar WebSocket y fuente de audio",ConfigurarObs),
            Boton("Olvidar contraseña de OBS",()=>{cfg.DeleteValue("ObsClave",false);IniciarObs();})});
        Opciones(paginas,mostrar);
        var perf=paginas["Perfiles"];
        var elegir=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        for(int i=1;i<=5;i++)elegir.Items.Add(NombrePerfil(i));
        elegir.SelectedIndex=perfil-1;
        Fila(perf,"Perfil al guardar",elegir);
        perf.Controls.Add(Boton("Renombrar el perfil actual",()=>{Renombrar();elegir.Items[perfil-1]=NombrePerfil(perfil);}));
        perf.Controls.Add(Boton("Exportar perfil guardado",()=>ArchivoPerfil(false)));
        perf.Controls.Add(Boton("Importar JSON",()=>ArchivoPerfil(true)));
        var guardarJuegos=Juegos(perf);
        paginas["Atajos"].Controls.AddRange(new Control[]{Nota("Ctrl + Alt + F9    Configurar o bloquear\nCtrl + Alt + F10  Editar el chat",66),Boton("Configurar los cinco atajos",EditarAtajos)});
        var medicion=Nota("CPU y memoria de Mirador. El muestreo solo se activa al pulsar.",106);
        var medir=Boton("Medir rendimiento durante 3 s",()=>{});
        medir.Click+=async(s,e)=>{
            medir.Enabled=false;
            medicion.Text="Midiendo la interfaz…";
            try{
                int puerto=fuente==""?0:(int)cfg.GetValue("ObsPuerto",4455);
                string clave=puerto==0?"":ClaveObs();
                var datos=System.Threading.Tasks.Task.Run(()=>Obs.Diagnostico(puerto,clave));
                using(var proceso=System.Diagnostics.Process.GetCurrentProcess()){
                    long dibujos=vista.repintados,entradas=vista.recibidos;
                    var cpu=proceso.TotalProcessorTime;
                    var muestra=System.Diagnostics.Stopwatch.StartNew();
                    await System.Threading.Tasks.Task.Delay(3000);
                    if(f.IsDisposed)return;
                    proceso.Refresh();
                    double t=muestra.Elapsed.TotalSeconds;
                    string cifras=string.Format("CPU {0:F1} % de un núcleo · RAM {1:F1} MiB\nGIF visibles · {2} identificadores\n{3:F1} repintados/s · {4:F1} mensajes/s\n",
                        (proceso.TotalProcessorTime-cpu).TotalSeconds*100/t,proceso.WorkingSet64/1048576.0,
                        vista.Animados,(vista.repintados-dibujos)/t,(vista.recibidos-entradas)/t);
                    string estado=await datos;
                    if(!f.IsDisposed)medicion.Text=cifras+estado;
                }
            }catch(Exception){if(!f.IsDisposed)medicion.Text="Medición no disponible.";}
            finally{if(!f.IsDisposed)medir.Enabled=true;}
        };
        paginas["Diagnóstico"].Controls.AddRange(new Control[]{medir,medicion,log,Boton("Historial de consultas",Diagnostico),Boton("Vaciar caché en disco",async()=>{
            try{resultado=await System.Threading.Tasks.Task.Run(()=>Emotes.Limpiar())+" imágenes borradas del disco.";}
            catch(Exception){resultado="No se pudo vaciar la caché.";}
            MessageBox.Show(resultado,"Mirador");
        })});
        var reloj=new Timer{Interval=750};
        Action actualizar=()=>{
            version.Text=resultado;
            auth.Text=twitch.Conectado?"Sesión de Twitch activa":"Sin sesión · IVR y DecAPI disponibles";
            obs.Text="Solo lectura   ·   "+estadoObs+"\n"+fuente;
            log.Text=auth.Text+"\nChat · "+estadoChat+"\nOBS · "+estadoObs+"\n"+diagnostico+"\nAplicación · "+juegoActual;
        };
        reloj.Tick+=(s,e)=>actualizar();actualizar();reloj.Start();
        bool guardar=false;
        var ok=Boton("Guardar y bloquear",()=>{
            if(Canal.Nombre(nombre.Text)==""){ir("General");nombre.Focus();MessageBox.Show(f,"Introduce el canal de Twitch.");return;}
            guardar=true;f.Close();
        });
        ok.Dock=DockStyle.Fill;ok.BackColor=acento;pie.Controls.Add(ok);f.AcceptButton=ok;
        f.FormClosed+=(s,e)=>{
            reloj.Dispose();seccionChat=null;ajustes=null;vista.redimensionar=null;
            if(IsDisposed||Disposing)return;
            editar=arrastre=false;Cursor=Cursors.Default;UpdateStyles();
            if(guardar){
                if(inicio.Checked!=Inicio())Inicio(inicio.Checked);
                cfg.SetValue("BuscarVersion",buscar.Checked?1:0);cfg.SetValue("BajarVersion",bajar.Checked?1:0);
                foreach(var a in esquema)cfg.SetValue(a[1],estilo[a[1]]);
                guardarJuegos();
                cfg.SetValue("Chat",activo.Checked?1:0);
                cfg.SetValue("ChatX",vista.Left);cfg.SetValue("ChatY",vista.Top);
                cfg.SetValue("ChatW",vista.Width);cfg.SetValue("ChatH",vista.Height);
                cfg.SetValue("ChatPx",vista.letra);cfg.SetValue("ChatTiempo",vista.segundos);cfg.SetValue("ChatFondo",vista.fondo);
                cfg.SetValue("IntervaloSegundos",(int)intervalo.Value);
                bool cambia=canal!=Canal.Nombre(nombre.Text);
                canal=Canal.Nombre(nombre.Text);Guardar();
                if(vista!=chat)vista.Close();else vista.Edicion(false);
                if(cambia){valor="…";ArrancarChat();}
                int antes=intervaloMs;AplicarPerfil();
                if(antes==intervaloMs&&(cambia||sondeo==null))Actualizar();
                CambiarPerfil(elegir.SelectedIndex+1);
            }else{
                pixels=px;tinta=old;Location=pos;LeerEstilo();
                if(vista!=chat)vista.Close();
                else{vista.LeerPerfil(cfg);vista.Location=original;vista.Edicion(false);vista.Show();}
            }
            if(canal==""){Close();return;}
            Pintar();
        };
        ir("General");mostrar();f.Show();nombre.SelectAll();nombre.Focus();
    }
}
