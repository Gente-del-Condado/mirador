using System.Linq;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Mirador {
    CancellationTokenSource escucha;
    string fuente="",estadoObs="Desactivado";
    bool? silencio;
    string rec="unknown",live="unknown";
    Form ajustesObs;
    string ClaveObs(){
        var bytes=cfg.GetValue("ObsClave") as byte[];
        if(bytes!=null)try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser));}
        catch(CryptographicException){}
        return "";
    }
    string datosObs="",extrasObs="";
    string Extras(){return string.Join(",",Obs.Campos.Where(Si));}
    void IniciarObs(){
        extrasObs=Extras();datosObs="";
        if(escucha!=null)escucha.Cancel();
        fuente=(string)cfg.GetValue("ObsFuente","");
        silencio=null;rec=live="unknown";
        estadoObs=fuente==""?"Desactivado":"Conectando…";
        Pintar();
        if(fuente=="")return;
        escucha=new CancellationTokenSource();
        var ct=escucha.Token;
        int puerto=(int)cfg.GetValue("ObsPuerto",4455);
        string nombre=fuente,clave=ClaveObs();
        var ui=SynchronizationContext.Current;
        Task.Run(()=>Obs.Vigilar(puerto,clave,nombre,(mute,estado,r,l)=>ui.Post(_=>{
            if(ct.IsCancellationRequested || IsDisposed)return;
            estadoObs=estado;
            if(silencio!=mute || rec!=r || live!=l){silencio=mute;rec=r;live=l;Pintar();}
            if(r=="unknown"&&l=="unknown"&&datosObs!=""){datosObs="";Pintar();}
        },null),ct,extrasObs,texto=>ui.Post(_=>{
            if(ct.IsCancellationRequested||IsDisposed||texto==datosObs)return;
            datosObs=texto;Pintar();
        },null)));
    }
    void ConfigurarObs(){
        if(ajustesObs!=null){ajustesObs.Activate();return;}
        var f=ajustesObs=new Form{Text="Mirador 2.0   ·   Micrófono de OBS",Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,TopMost=true,Icon=tray.Icon,ClientSize=new Size(460,430),
            BackColor=Color.FromArgb(26,24,36),ForeColor=Color.White};
        f.Controls.Add(new Label{Text="En OBS, abre Herramientas → Ajustes del servidor\nWebSocket y habilita el servidor en este PC.",Left=20,Top=15,Width=425,Height=49});
        f.Controls.Add(new Label{Text="Puerto",Left=20,Top=75,AutoSize=true});
        f.Controls.Add(new Label{Text="Contraseña de OBS WebSocket",Left=127,Top=75,AutoSize=true});
        var puerto=new NumericUpDown{Minimum=1,Maximum=65535,Value=(int)cfg.GetValue("ObsPuerto",4455),Left=20,Top=101,Width=95};
        var clave=new TextBox{Left=127,Top=101,Width=313,UseSystemPasswordChar=true,Text=ClaveObs()};
        var listar=new Button{Text="Conectar y buscar fuentes de audio",Left=20,Top=143,Width=420,Height=36,FlatStyle=FlatStyle.Flat};
        var lista=new ComboBox{Left=20,Top=194,Width=420,DropDownStyle=ComboBoxStyle.DropDownList};
        var info=new Label{Left=20,Top=237,Width=420,Height=48,Text=fuente==""?"Conecta con OBS y elige una fuente.":fuente+" · "+estadoObs};
        var guardar=new Button{Text="Guardar fuente",Enabled=false,Left=20,Top=365,Width=215,Height=42,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(108,65,215)};
        var quitar=new Button{Text="Quitar indicadores",Left=248,Top=365,Width=192,Height=42,FlatStyle=FlatStyle.Flat};
        f.Controls.AddRange(new Control[]{puerto,clave,listar,lista,info,guardar,quitar});
        f.Controls.Add(new Label{Text="Verde · Sin silenciar      Rojo · Silenciado\nREC · Grabación    LIVE · Directo    ? · Sin datos",Left=20,Top=299,Width=420,Height=54});
        var cancelar=new CancellationTokenSource();
        EventHandler limpiar=(s,e)=>{lista.Items.Clear();guardar.Enabled=false;};
        puerto.ValueChanged+=limpiar;clave.TextChanged+=limpiar;
        lista.SelectedIndexChanged+=(s,e)=>guardar.Enabled=lista.SelectedIndex>=0;
        listar.Click+=async(s,e)=>{
            limpiar(s,e);
            int port=(int)puerto.Value;string pass=clave.Text;
            listar.Enabled=puerto.Enabled=clave.Enabled=false;
            info.Text="Buscando fuentes de audio…";
            try{
                var fuentes=await Task.Run(()=>Obs.Fuentes(port,pass,cancelar.Token));
                if(f.IsDisposed)return;
                lista.Items.AddRange(fuentes.ToArray());
                lista.SelectedIndex=fuentes.Contains(fuente)?fuentes.IndexOf(fuente):fuentes.Count==1?0:-1;
                info.Text=fuentes.Count==0?"OBS no tiene fuentes de audio disponibles.":"Elige una fuente y pulsa Guardar fuente.";
            }catch(Exception ex){
                if(!f.IsDisposed)info.Text=ex is System.IO.InvalidDataException?ex.Message:"No se pudo conectar. Revisa OBS, el puerto y la contraseña.";
            }finally{if(!f.IsDisposed)listar.Enabled=puerto.Enabled=clave.Enabled=true;}
        };
        guardar.Click+=(s,e)=>{
            if(lista.SelectedIndex<0)return;
            try{
                if(clave.Text=="")cfg.DeleteValue("ObsClave",false);
                else cfg.SetValue("ObsClave",ProtectedData.Protect(Encoding.UTF8.GetBytes(clave.Text),null,DataProtectionScope.CurrentUser));
                cfg.SetValue("ObsPuerto",(int)puerto.Value);
                cfg.SetValue("ObsFuente",(string)lista.SelectedItem);GuardarPerfil();
                IniciarObs();f.Close();
            }catch(Exception){info.Text="No se pudo guardar la configuración de OBS.";}
        };
        quitar.Click+=(s,e)=>{cfg.DeleteValue("ObsFuente",false);GuardarPerfil();IniciarObs();f.Close();};
        f.FormClosed+=(s,e)=>{cancelar.Cancel();ajustesObs=null;};
        f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
        f.Show();
    }
    int Unidades(string clave,string estado){
        if(N(clave)==0 || (Si("activos")&&estado=="off"))return 0;
        return Si("compacto")?1:2;
    }
    int Bloques(){return fuente==""?0:(N("micro")>0?1:0)+Unidades("grabacion",rec)+Unidades("directo",live);}
    void DibujarMicro(Graphics g,float x,float y){
        bool vertical=Si("vertical");
        foreach(string clave in new[]{"micro","grabacion","directo"}){
            string estadoSalida=clave=="grabacion"?rec:live;
            int n=clave=="micro"?(N("micro")>0?1:0):Unidades(clave,estadoSalida);
            if(n==0)continue;
            var saved=g.Save();
            g.TranslateTransform(x,y);g.ScaleTransform(pixels/32f,pixels/32f);
            int alpha=Alfa(clave);
            if(clave=="micro")Micro(g,alpha);
            else EtiquetaObs(g,estadoSalida,clave=="grabacion",alpha,Si("compacto"));
            g.Restore(saved);
            if(vertical)y+=pixels;else x+=n*pixels;
        }
    }
    void Micro(Graphics g,int alpha){
        Color color=silencio==null?Color.Silver:silencio.Value?Color.FromArgb(255,60,74):Color.FromArgb(43,238,128);
        color=Color.FromArgb(alpha,color);
        using(var capsula=new GraphicsPath())
        using(var pie=new GraphicsPath()){
            capsula.AddArc(8,2,10,10,180,180);capsula.AddArc(8,9,10,10,0,180);capsula.CloseFigure();
            pie.AddArc(4,5,18,18,0,180);pie.StartFigure();pie.AddLine(13,23,13,28);
            pie.StartFigure();pie.AddLine(8,28,18,28);
            using(var borde=new Pen(Color.FromArgb(alpha,Color.Black),5.6f){StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var linea=new Pen(color,2.7f){StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var relleno=new SolidBrush(color)){
                g.DrawPath(borde,pie);g.DrawPath(borde,capsula);g.FillPath(relleno,capsula);g.DrawPath(linea,pie);
                if(silencio==true){g.DrawLine(borde,2,4,24,26);g.DrawLine(linea,2,4,24,26);}
                if(silencio==null){g.FillEllipse(Brushes.Black,11,6,4,4);g.FillEllipse(Brushes.Black,11,13,4,4);}
            }
        }
    }
    static void EtiquetaObs(Graphics g,string estado,bool grabacion,int alpha,bool compacto){
        string texto=grabacion?"REC":"LIVE";
        if(estado=="paused")texto="PAUSA";
        if(estado=="unknown")texto+="?";
        if(estado=="reconnecting" || estado=="changing")texto+="…";
        Color color=estado=="on"?(grabacion?Color.FromArgb(255,60,74):Color.FromArgb(43,238,128)):
            estado=="off" || estado=="unknown"?Color.Silver:Color.FromArgb(255,190,45);
        color=Color.FromArgb(alpha,color);
        if(compacto){
            using(var borde=new Pen(Color.FromArgb(alpha,Color.Black),5))
            using(var linea=new Pen(color,2.7f))
            using(var b=new SolidBrush(color)){
                if(estado=="paused"||estado=="unknown"||estado=="changing"||estado=="reconnecting"){
                    using(var tipo=new Font("Segoe UI",18,FontStyle.Bold,GraphicsUnit.Pixel))
                        g.DrawString(estado=="paused"?"Ⅱ":estado=="unknown"?"?":"…",tipo,b,5,3);
                }else if(grabacion){
                    g.DrawEllipse(borde,6,6,20,20);g.FillEllipse(b,6,6,20,20);
                }else{
                    foreach(var pen in new[]{borde,linea})foreach(int r in new[]{8,13})
                        foreach(int ang in new[]{-45,135})g.DrawArc(pen,16-r,16-r,2*r,2*r,ang,90);
                    g.FillEllipse(b,12,12,8,8);
                }
            }
            return;
        }
        using(var path=new GraphicsPath())
        using(var font=new FontFamily("Segoe UI"))
        using(var mat=new Matrix())
        using(var borde=new Pen(Color.FromArgb(alpha,Color.Black),3){LineJoin=LineJoin.Round})
        using(var tinta=new SolidBrush(color)){
            path.AddString(texto,font,(int)FontStyle.Bold,18,Point.Empty,StringFormat.GenericTypographic);
            var box=path.GetBounds();
            float escala=Math.Min(1f,58/box.Width);
            mat.Translate(30,16);mat.Scale(escala,escala);
            mat.Translate(-box.X-box.Width/2,-box.Y-box.Height/2);path.Transform(mat);
            g.DrawPath(borde,path);g.FillPath(tinta,path);
        }
    }
}
