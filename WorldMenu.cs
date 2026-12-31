using GeoScan.Core;
using System;
using System.IO;
using System.Windows.Forms;

// What a suspended world needs to continue where it stopped.
partial class Stash {
 internal Places World;
 internal CompassPoint[] Deaths;
 internal bool Recovering,Manual,Returning;
 internal System.Collections.Generic.List<int[]> Points;
}
partial class Radar {
 Stash stash;
 partial void CaptureRoute(Stash s);
 partial void RestoreRoute(Stash s);
 internal string SuspendedWorld {get{return stash==null||places!=null?null:stash.World.Name;}}
 // Continuity is unknown: stop writing to the profile until the player confirms it.
 void Suspend(){
  gate.Clear();
  var keep=stash;
  if(places!=null){
   keep=new Stash{World=places,Deaths=deaths,Recovering=recovery.active,Manual=manualView,Returning=returnHome,
    Points=new System.Collections.Generic.List<int[]>(trail.points)};
   CaptureRoute(keep);
  }
  SetWorld(null);stash=keep;
  if(AlertChanged!=null)AlertChanged();
 }
 internal void Discontinuity(){Suspend();}
 internal void Resume(){
  var s=stash;if(s==null)return;
  if(health.State!=Health.Live||!health.Fresh)throw new InvalidOperationException("Aguarde a leitura ao vivo para retomar o mundo.");
  SetWorld(s.World);
  deaths=s.Deaths;compass=deaths[0];recovery.active=s.Recovering;manualView=s.Manual;returnHome=s.Returning;
  trail.points.AddRange(s.Points);
  RestoreRoute(s);
  if(AlertChanged!=null)AlertChanged();
 }
 partial void ChangeRoute();
 partial void StartHistory();
 partial void Recognize(System.Collections.Generic.List<string[]> rows);
 partial void ResetRecognition();
 partial void ClearDestination();
 partial void MoveRoute(int[] pos,bool death);
 Places places;
 CompassPoint[] deaths;
 int generation;
 void SetWorld(Places world){
  var home=world==null?null:world.ReadHome();
  var points=new CompassPoint[3];
  for(int i=0;i<3;i++)points[i]=new CompassPoint(world==null?null:world.InDimension(i).Death);
  var next=new Recovery(world==null?null:world.Manual);
  ChangeRoute();ResetRecognition();
  stash=null;gate.Clear();
  places=world;deaths=points;compass=points[0];recovery=next;StartHistory();
  trail.home=home;trail.points.Clear();away=manualView=returnHome=showTrail=showDrops=showSites=false;
  drops=new Drops();arrival.Reset();chosen=null;generation++;Invalidate();
 }
 bool ReadDeath(string[] row){
  int dim=0;
  if(row!=null&&row.Length==5&&!int.TryParse(row[4],out dim))return false;
  if(dim<0||dim>2)return false;
  if(deaths==null)return compass.Update(dim==0?row:null);
  bool changed=false;
  for(int i=0;i<3;i++){
   if(i==dim)changed=deaths[i].Update(row);
   else deaths[i].Update(null);
  }
  if(dim!=0&&deaths[dim].fresh)compass.point=null;
  return dim==0&&changed;
 }
 void ChooseWorld(bool import){
  int token=generation;
  try{
   using(var f=new Form{Text="GeoScan · Perfil do mundo",Width=430,Height=220,
     StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
    var box=new ComboBox{Left=16,Top=68,Width=380,Text=places==null?"":places.Name};
    box.Items.AddRange(Places.List(prefsDir));
    string legacy=Path.Combine(prefsDir,"ultima-morte.csv");
    int dim=0;
    if(import){
     var fields=File.ReadAllText(legacy).Trim().Split(',');
     if(fields.Length!=5||!int.TryParse(fields[4],out dim)||dim<0||dim>2)throw new InvalidDataException("Morte antiga inválida.");
    }
    var ok=new Button{Text=import?"Importar cópia":"Ativar perfil",Left=246,Top=116,Width=150,Height=34,DialogResult=DialogResult.OK};
    var cancel=new Button{Text="Cancelar",Left=16,Top=116,Width=110,Height=34,DialogResult=DialogResult.Cancel};
    f.Controls.AddRange(new Control[]{box,ok,cancel,new Label{Left=16,Top=15,Width=382,Height=49,
     Text=import?"Copiar morte antiga ("+new[]{"Mundo superior","Nether","End"}[dim]+"). Selecione ou digite o perfil de destino. O original será mantido.":"Confirme o mundo atual ou digite um novo nome. Ao trocar de mundo, selecione o perfil novamente. Pontos temporários serão descartados."}});
    f.AcceptButton=ok;f.CancelButton=cancel;
    if(f.ShowDialog()!=DialogResult.OK)return;
    var selected=new Places(prefsDir,box.Text,dim);
    if(import){selected.Import(legacy);MessageBox.Show("Cópia importada em "+selected.Name+". Ative o perfil para consultar.");return;}
    if(token!=generation||health.State!=Health.Live)throw new InvalidOperationException("A leitura mudou. Confirme novamente ao vivo.");
    selected.Create();SetWorld(selected);
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,"GeoScan · Perfil");}
 }
 void AddWorldMenu(ContextMenuStrip menu){
  var item=new ToolStripMenuItem();
  item.DropDownItems.Add("Escolher ou criar perfil…",null,(o,e)=>ChooseWorld(false));
  item.DropDownItems.Add("Usar sessão temporária",null,(o,e)=>SetWorld(null));
  item.DropDownItems.Add("Importar morte antiga…",null,(o,e)=>ChooseWorld(true));
  menu.Items.Insert(0,item);
  var resume=new ToolStripMenuItem();
  resume.Click+=(o,e)=>{try{Resume();}catch(Exception ex){MessageBox.Show(ex.Message,"GeoScan · Perfil");}};
  menu.Items.Insert(1,resume);
  menu.Opening+=(o,e)=>{
   resume.Visible=SuspendedWorld!=null;resume.Text="Retomar mundo · "+SuspendedWorld;
   item.Text="Mundo · "+(places==null?"Temporário":places.Name);
   item.DropDownItems[0].Enabled=health.State==Health.Live;
   item.DropDownItems[2].Enabled=File.Exists(Path.Combine(prefsDir,"ultima-morte.csv"));
  };
 }
}
