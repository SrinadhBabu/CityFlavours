using System;
using System.Linq;
using System.Collections.Generic;
using Game;
using Game.Modding;
using Game.Simulation;
using Game.Citizens;
using Game.Companies;
using Game.Buildings;
using Game.Vehicles;
using Game.Prefabs;
using Game.Common;
using Unity.Entities;
using Unity.Collections;
using UnityEngine;
using Pos=Game.Objects.Transform;
[assembly:System.Reflection.AssemblyVersion("0.2.5.0")]
namespace CityFlavours {
using Money=Game.Economy.Resources;
using Goods=Game.Economy.Resource;
using Game.SceneFlow;
using Colossal.Localization;
public class Mod:IMod {
 internal static bool live;
 public void OnLoad(UpdateSystem u){live=true;u.UpdateAt<MarketSystem>(SystemUpdatePhase.GameSimulation);}
 public void OnDispose(){live=false;Panel.Cleanup();}
}
public class Panel:MonoBehaviour {
 internal static Panel instance;
 internal MarketSystem market;
 internal static void Cleanup(){if(instance!=null)Destroy(instance.gameObject);instance=null;}
 void OnGUI(){if(Mod.live && market!=null && market.World.IsCreated)market.Draw();}
}
public partial class MarketSystem:GameSystemBase {
 static readonly string[] brands={"BiteRush","FreshGo","DashDish","Mealora","FoodFleet","HungryBee","DineDirect","CraveNow","LocalBites","Feastly"};
 static readonly string[] colors={"FF9933","80DF68","FF7575","CD97FF","64BBFF","FFD953","DFE6EF","FF98C7","EBB880","5DEADB"};
 class Shop {
  public Entity company,site;
  public Vector3 point;
  public string title;
  public int size;
 }
 class App {
  public Platform p;
  public Entity owner;
  public string name;
  public int minutes,last,failed;
  public decimal share,profit;
 }
 class Run {
  public Delivery order;
  public string pickup,ride="No vehicle observed"; public bool requireRide,observed; public uint legStart; public bool live; public string phase="Trip requested"; public Entity car,driver,payer,earner,place,customer;
  public App app;
  public Shop shop;
  public uint started;
  public string label,address,area;
  public bool hotel;
  public int id,cost;
  public Vector3 goal,rideStart; public Entity sampled,reserved; public bool moved;
 }
 EntityQuery shops,homes,tourists;
 List<string> history=new List<string>();
 List<Shop> kitchens=new List<Shop>();
 List<App> apps=new List<App>();
 List<Run> active=new List<Run>();
 List<string> receipts=new List<string>(); List<string> log=new List<string>(), reviews=new List<string>();
 HashSet<Entity> hotelSites=new HashSet<Entity>();
 List<KeyValuePair<Entity,Entity>> guests=new List<KeyValuePair<Entity,Entity>>();
 Dictionary<Entity,App> loyalty=new Dictionary<Entity,App>();
 Dictionary<Entity,int> wages=new Dictionary<Entity,int>();
 Dictionary<Entity,uint> cooldown=new Dictionary<Entity,uint>();
 List<Entity> residents=new List<Entity>();
 string diagnostic="Waiting for first sample";
 
 uint frame,previous,chirped; int reviewed=-1;
 Dictionary<Entity,App> unhappy=new Dictionary<Entity,App>();
 int sampledHomes,issued,completed,hotels,switches,failed,vehicles,travelers,available,paid,sequence;
 float hour,flow;
 bool strict=true; bool rain,snow,transfer,social=true,broken;
 string Clock=>TimeSpan.FromMinutes((int)(hour*60)%1440).ToString(@"hh\:mm");
 string status="Waiting for simulation",season="",comparison="";
 SimulationSystem sim;
 TimeSystem clock;
 ClimateSystem climate;
 TrafficFlowSystem roads;
 Game.UI.NameSystem names;
 PrefabSystem prefabs;
 readonly Dictionary<string,CitizenChirpPrefab> posts=new Dictionary<string,CitizenChirpPrefab>();
 protected override void OnCreate(){
  base.OnCreate();
  shops=GetEntityQuery(ComponentType.ReadOnly<CompanyData>(),ComponentType.ReadOnly<PropertyRenter>(),ComponentType.ReadOnly<PrefabRef>(),ComponentType.Exclude<Deleted>());
  homes=GetEntityQuery(ComponentType.ReadOnly<Household>(),ComponentType.ReadOnly<HouseholdCitizen>(),ComponentType.ReadOnly<PropertyRenter>(),ComponentType.Exclude<TouristHousehold>(),ComponentType.Exclude<Deleted>());
  tourists=GetEntityQuery(ComponentType.ReadOnly<TouristHousehold>(),ComponentType.Exclude<Deleted>());
 }
 protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose,GameMode mode){
  base.OnGamePreload(purpose,mode);Reset();Panel.Cleanup();
 }
 protected override void OnDestroy(){Panel.Cleanup();base.OnDestroy();}
 void Reset(){
  receipts.Clear();active.Clear();history.Clear();apps.Clear();kitchens.Clear();guests.Clear();hotelSites.Clear();log.Clear();reviews.Clear();loyalty.Clear();unhappy.Clear();wages.Clear();cooldown.Clear();residents.Clear();watching=Entity.Null;focusOrder=0;onlyLate=false;scroll=Vector2.zero;
  page=selected=kitchenPage=sampledHomes=vehicles=available=travelers=0;dispatchEnabled=true;open=false;content=0;diagnostic="Scanning city";
  issued=completed=hotels=switches=failed=paid=sequence=0;reviewed=-1;chirped=previous=0;strict=true;transfer=broken=false;comparison="";
 }
 bool Valid(Entity e)=>e!=Entity.Null && EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e);
 bool Has<T>(Entity e) where T:unmanaged,IComponentData=>Valid(e)&&EntityManager.HasComponent<T>(e);
 T Read<T>(Entity e) where T:unmanaged,IComponentData=>EntityManager.GetComponentData<T>(e);
 Vector3 At(Entity e)=>Read<Pos>(e).m_Position;
 Entity Site(Entity e)=>Has<PropertyRenter>(e)?Read<PropertyRenter>(e).m_Property:e;
 string Label(Entity e){
  if(!Valid(e))return "Unavailable";
  try{string n=names.GetRenderedLabelName(e);if(!String.IsNullOrWhiteSpace(n)&&!n.Contains("[")&&!n.Contains("_"))return n;}catch{}
  return "Site "+e.Index;
 }
 static void Note(List<string> list,string line){list.Insert(0,line);if(list.Count>40)list.RemoveAt(40);}
 protected override void OnUpdate(){
  if(!Mod.live || broken)return;
  try{
   sim=World.GetExistingSystemManaged<SimulationSystem>();
   if(sim==null)return;
   frame=sim.frameIndex;
   if(frame<previous)Reset();
   
   if(previous!=0 && frame-previous<16)return;
   previous=frame;
   if(Panel.instance==null){
    var go=new GameObject("City Flavours");UnityEngine.Object.DontDestroyOnLoad(go);
    Panel.instance=go.AddComponent<Panel>();Panel.instance.market=this;
   }
   clock=World.GetExistingSystemManaged<TimeSystem>();climate=World.GetExistingSystemManaged<ClimateSystem>();
   roads=World.GetExistingSystemManaged<TrafficFlowSystem>();names=World.GetExistingSystemManaged<Game.UI.NameSystem>();
   prefabs=World.GetExistingSystemManaged<PrefabSystem>();
   if(clock==null || climate==null)return;
   hour=clock.normalizedTime*24;rain=climate.isRaining;snow=climate.isSnowing;
   season=(climate.currentSeasonName??"Changing").Replace("Season","");
   flow=roads==null?0:roads.cityAverageTrafficFlow;
   int currentHour=(int)hour%24;
   if(reviewed>=0&&reviewed!=currentHour)Review();
   reviewed=currentHour;
   if(sequence==0 && posts.Count==0)RegisterPosts();if(sequence++%256==0)Refresh();
   if(sequence%32==1&&dispatchEnabled)Dispatch();else if(!dispatchEnabled)diagnostic="New orders paused";
   for(int i=active.Count-1;i>=0;i--)Track(i);

   status=kitchens.Count==0?"No meal producers found":apps.Count==0?"Waiting for business owners":"Restaurant pickup   /   Building entry required   /   "+diagnostic+"";
  }catch(Exception ex){broken=true;status="Paused: "+ex.Message;Debug.LogError("[City Flavours] "+ex);}
 }
 void Refresh(){
  kitchens.Clear();guests.Clear();hotelSites.Clear();
  residents.Clear();
  using(var data=homes.ToEntityArray(Allocator.TempJob)){
   int step=Math.Max(1,data.Length/3000);
   for(int i=(sequence/256)%step;i<data.Length;i+=step)residents.Add(data[i]);
  }
  foreach(var key in cooldown.Where(x=>frame-x.Value>32768).Select(x=>x.Key).ToArray())cooldown.Remove(key);
  var firms=new List<Shop>();
  using(var data=shops.ToEntityArray(Allocator.TempJob)){
   foreach(var e in data){
    Entity building=Site(e);if(!Has<Pos>(building))continue;
    var prefab=Read<PrefabRef>(e).m_Prefab;
    var s=new Shop{company=e,site=building,point=At(building),size=EntityManager.HasBuffer<Employee>(e)?EntityManager.GetBuffer<Employee>(e,true).Length:0};
    if(Has<IndustrialProcessData>(prefab)&&Read<IndustrialProcessData>(prefab).m_Output.m_Resource==Goods.Meals){
     s.title=Label(building);kitchens.Add(s);
    }
    if(s.size>0)firms.Add(s);
   }
  }
  foreach(var a in apps.Where(a=>!Valid(a.owner)).ToArray()){if(a.owner!=Entity.Null){a.owner=Entity.Null;a.name="Awaiting operator";Note(log,a.p.Brand+" suspended");}}
  int cap=Math.Min(10,2+kitchens.Count/5);
  foreach(var s in firms.OrderByDescending(v=>v.size)){
   if(kitchens.Count==0)break;
   var vacant=apps.FirstOrDefault(a=>a.owner==Entity.Null&&!active.Any(r=>r.app==a));
   if(apps.Count>=cap&&vacant==null)break;
   if(apps.Any(a=>a.owner==s.company))continue;
   if(vacant!=null){vacant.owner=s.company;vacant.p.Owner=s.company.Index;vacant.name=Label(s.site);Note(log,vacant.p.Brand+" reopened");continue;}
   string brand=brands.First(b=>!apps.Any(a=>a.p.Brand==b));
   apps.Add(new App{p=new Platform(brand,s.company.Index,500),owner=s.company,name=Label(s.site)});
   Note(log,brand+" launched by "+Label(s.site));
  }
  using(var data=tourists.ToEntityArray(Allocator.TempJob)){
   travelers=data.Length;
   foreach(var h in data){
    var site=Site(Read<TouristHousehold>(h).m_Hotel);
    if(!Has<Pos>(site))continue;
    hotelSites.Add(site);
    if(Cash(h)>=20&&Member(h,site,false)!=Entity.Null)
     guests.Add(new KeyValuePair<Entity,Entity>(site,h));
   }
  }
 }
 void Review(){
  int n=apps.Sum(a=>a.p.Delivered-a.last);
  if(n==0)return;
  Note(history,"Hour "+reviewed.ToString("00")+":00"+"    /    "+n+" arrivals    /    "+apps.OrderByDescending(t=>t.p.Delivered-t.last).First().p.Brand+" led    /    "+(snow?"Snow":rain?"Rain":"Dry"));
  var old=apps.ToDictionary(a=>a,a=>a.p.Discount);
  foreach(var a in apps){
   decimal share=(a.p.Delivered-a.last)/(decimal)n;
   a.p.ReviewMarket(a.last==0?1m/apps.Count:a.share,share,old.Where(k=>k.Key!=a).Select(k=>k.Value).DefaultIfEmpty().Max());
   a.share=share;a.last=a.p.Delivered;
   if(old[a]!=a.p.Discount)Note(log,a.p.Brand+" changed its discount to "+a.p.Discount.ToString("P0"));
  }
 }
 bool Inside(Entity c,Entity site)=>Has<CurrentBuilding>(c)&&Read<CurrentBuilding>(c).m_CurrentBuilding==site;
 bool Free(Entity c)=>Has<Citizen>(c)&&!Has<HealthProblem>(c)&&!Has<TravelPurpose>(c)&&!Has<Target>(c)&&
  EntityManager.HasBuffer<TripNeeded>(c)&&EntityManager.GetBuffer<TripNeeded>(c,true).Length==0;
 bool Send(Entity c,Entity from,Entity to,int id,bool drop){
  if(!Inside(c,from)||!Free(c)||!Has<PrefabRef>(to)||from==to)return false;
  EntityManager.GetBuffer<TripNeeded>(c).Add(new TripNeeded{m_TargetAgent=to,m_Data=DispatchRules.Token(id,drop),m_Purpose=Game.Citizens.Purpose.Traveling,m_Priority=128});
  return true;
 }
 bool OnShift(Entity c){
  if(!Has<Worker>(c))return true;
  var shift=Read<Worker>(c).m_Shift;
  return DispatchRules.OnShift(hour,shift==Workshift.Day,shift==Workshift.Evening);
 }
 Entity Member(Entity h,Entity site,bool courier){
  if(!Valid(h)||cooldown.ContainsKey(h)||!EntityManager.HasBuffer<HouseholdCitizen>(h))return Entity.Null;
  var people=EntityManager.GetBuffer<HouseholdCitizen>(h,true);
  foreach(var person in people){
   var c=person.m_Citizen;
   if(!Inside(c,site)||!Has<Citizen>(c)||Read<Citizen>(c).GetAge()!=CitizenAge.Adult||Has<HealthProblem>(c))continue;
   bool member=Has<HouseholdMember>(c)&&Read<HouseholdMember>(c).m_Household==h;
   bool queued=EntityManager.HasBuffer<TripNeeded>(c)&&EntityManager.GetBuffer<TripNeeded>(c,true).Length!=0;
   if(!DispatchRules.Available(member,Has<TravelPurpose>(c),Has<Target>(c),queued))continue;
   if(!courier)return c;
   if(!Free(c)||OnShift(c))continue;
   if(Vehicle(c,h,site)!=Entity.Null)return c;
  }
  return Entity.Null;
 }
 Entity Vehicle(Entity c,Entity h,Entity home){
  if(Has<CarKeeper>(c)){
   if(EntityManager.IsComponentEnabled<CarKeeper>(c)){
    var v=Read<CarKeeper>(c).m_Car;
    return Has<ParkedCar>(v)&&Has<Game.Vehicles.PersonalCar>(v)&&Read<Game.Vehicles.PersonalCar>(v).m_Keeper==c?v:Entity.Null;
   }
   if(EntityManager.HasBuffer<OwnedVehicle>(h)){
    foreach(var entry in EntityManager.GetBuffer<OwnedVehicle>(h,true)){
     var v=entry.m_Vehicle;
     if(Has<ParkedCar>(v)&&Has<Game.Vehicles.PersonalCar>(v)&&!Has<Game.Vehicles.Bicycle>(v)&&!Has<Game.Vehicles.DeliveryTruck>(v)&&
       Read<Game.Vehicles.PersonalCar>(v).m_Keeper==Entity.Null&&Has<Pos>(v)&&Vector3.Distance(At(v),At(home))<350)return v;
    }
   }
  }
  if(Has<BicycleOwner>(c)&&EntityManager.IsComponentEnabled<BicycleOwner>(c)){
   var v=Read<BicycleOwner>(c).m_Bicycle;
   if(Has<Game.Vehicles.Bicycle>(v))return v;
  }
  return Entity.Null;
 }
 int Stock(Entity e)=>Valid(e)&&EntityManager.HasBuffer<Money>(e)?Game.Economy.EconomyUtils.GetResources(Goods.Meals,EntityManager.GetBuffer<Money>(e,true)):0;
 void Dispatch(){
  vehicles=residents.Count;
  if(kitchens.Count==0||apps.Count==0||vehicles==0){diagnostic="Waiting for homes or shops";return;}
  int cap=(hour>=11&&hour<14||hour>=17&&hour<21)?10:5;
  if(active.Count>=cap){diagnostic="Dispatch limit "+cap;return;}
  int start=(int)((frame/512*97)%vehicles);
  available=0;sampledHomes=0;diagnostic="Seeking workers with vehicles";
  for(int j=0;j<Math.Min(120,vehicles);j++){
    sampledHomes++;
    var earner=residents[(start+j)%vehicles];
    var home=Site(earner);
    if(!Has<Pos>(home)||!Has<ResidentialProperty>(home)||active.Any(x=>x.payer==earner||x.earner==earner))continue;
    Entity driver=Member(earner,home,true);
    if(driver==Entity.Null||active.Any(x=>x.driver==driver))continue;
    available++;
    var here=At(home);Shop shop=null;float best=1200,score=float.MaxValue;
    foreach(var s in kitchens){
     float d=Vector3.Distance(here,s.point);
     int load=active.Count(x=>x.shop.company==s.company);
     if(s.site!=home&&d<1200&&d+load*200<score&&Valid(s.company)&&Site(s.company)==s.site&&load<Math.Max(1,s.size/2)&&(!transfer||Stock(s.company)>load)){shop=s;best=d;score=d+load*200;}
    }
    if(shop==null){diagnostic="No nearby kitchen with stock or capacity";continue;}
    Entity payer=Entity.Null,place=Entity.Null,customer=Entity.Null;
    bool hotel=false;float distance=1500;

    for(int k=0;k<48;k++){
     int guest=DispatchRules.GuestIndex(sequence/32,k,guests.Count);
     bool visitor=guest>=0;
     Entity h=visitor?guests[guest].Value:residents[(start+j+1+k*37)%vehicles];
     Entity b=visitor?guests[guest].Key:Site(h);
     if(visitor&&(!Has<TouristHousehold>(h)||Site(Read<TouristHousehold>(h).m_Hotel)!=b))continue;
     if(h==earner||b==home||b==shop.site||!Has<Pos>(b)||Cash(h)<20||active.Any(x=>x.payer==h||x.earner==h))continue;
     float d=Vector3.Distance(At(b),shop.point);
     if(d>=distance)continue;
     Entity who=Member(h,b,false);if(who==Entity.Null)continue;
     payer=h;customer=who;place=b;distance=d;hotel=visitor;
     if(hotel)break;
    }
    if(customer==Entity.Null){diagnostic="Seeking a customer at home";continue;}
    int km=Math.Max(1,Mathf.CeilToInt((best+distance)/1000));
    int delay=(snow?10:rain?5:0)+(flow>0&&flow<=100?(int)((100-flow)/6):0);
    int cost=1+km;
    var offers=apps.Where(a=>Valid(a.owner)).Select(a=>{
     int i=Array.IndexOf(brands,a.p.Brand);
     return a.p.Offer(20,km+new[]{7,3,5,8,4,3,4,5,3,4}[i],km+5+(i==0?2:0),7,30+km*16+new[]{4,11,13,3,8,13,10,8,12,7}[i],delay);
    }).Where(o=>!transfer||CanPay(o,payer,shop.company,earner,apps.First(x=>x.p==o.Provider).owner,out _,out _)).ToArray();
    loyalty.TryGetValue(payer,out var prior);
    unhappy.TryGetValue(payer,out var bad);
    var q=Quote.Choose(offers,Math.Min(60,Cash(payer)),hotel?.95m:.1m+payer.Index%9*.1m,p=>bad?.p==p?7m:prior?.p==p?-1.5m:0);
    if(q==null){diagnostic="No funded offer";continue;}
    var app=apps.First(a=>a.p==q.Provider);
    var order=new Delivery(q,driver.Index,0,place.Index);
    var vehicle=Vehicle(driver,earner,home);
    if(vehicle==Entity.Null)continue;
    if(!Send(driver,home,shop.site,issued+1,false)){diagnostic="Courier busy";continue;}
    Entity reserved=Entity.Null;
    if(!Has<Game.Vehicles.Bicycle>(vehicle)&&!EntityManager.IsComponentEnabled<CarKeeper>(driver)){
     var pc=Read<Game.Vehicles.PersonalCar>(vehicle);pc.m_Keeper=driver;
     EntityManager.SetComponentData(vehicle,pc);
     EntityManager.SetComponentData(driver,new CarKeeper{m_Car=vehicle});
     EntityManager.SetComponentEnabled<CarKeeper>(driver,true);reserved=vehicle;
    }
    if(prior!=null&&prior!=app){switches++;Note(log,prior.p.Brand+" → "+app.p.Brand+" • "+Label(customer));}
    loyalty[payer]=app;cooldown[earner]=cooldown[payer]=frame;
    comparison=string.Join("\n",offers.Select(o=>o.Provider.Brand+"    ₡"+o.Price.ToString("0")+"    "+o.Minutes+" min"+(o==q?"    ✓":"")));
    active.Add(new Run{reserved=reserved,order=order,requireRide=strict,live=transfer,driver=driver,payer=payer,customer=customer,earner=earner,place=place,app=app,shop=shop,goal=shop.point,id=++issued,legStart=frame,started=frame,hotel=hotel,label=Label(driver),address=Address(place),cost=cost,area=Has<Game.Areas.CurrentDistrict>(place)?Label(Read<Game.Areas.CurrentDistrict>(place).m_District):"Outside districts"});
    Note(log,Clock+"   #"+issued+"   "+Label(driver)+" sent to "+shop.title);
    diagnostic="Pickup requested";return;
   }
 }
 int Cash(Entity e)=>Valid(e)&&EntityManager.HasBuffer<Money>(e)?Game.Economy.EconomyUtils.GetResources(Goods.Money,EntityManager.GetBuffer<Money>(e,true)):0;
 int Elapsed(Run j)=>(int)((frame-j.started)*1440L/262144);

 string Address(Entity e){
  if(Valid(e)&&BuildingUtils.GetAddress(EntityManager,e,out Entity road,out int number)&&Valid(road))
   return number+" "+Label(road);
  return "Building #"+e.Index;
 }
 Entity Unit(Run r){
  if(!Has<CurrentTransport>(r.driver))return Entity.Null;
  var human=Read<CurrentTransport>(r.driver).m_CurrentTransport;
  if(!Has<Game.Creatures.Resident>(human)||Read<Game.Creatures.Resident>(human).m_Citizen!=r.driver)return Entity.Null;
  if(Has<Game.Creatures.CurrentVehicle>(human)){
   var car=Read<Game.Creatures.CurrentVehicle>(human).m_Vehicle;
   if(Has<Game.Vehicles.Bicycle>(car))return car;
   if(Has<Game.Vehicles.PersonalCar>(car)&&Read<Game.Vehicles.PersonalCar>(car).m_Keeper==r.driver&&!Has<ParkedCar>(car))return car;
  }
  return human;
 }
 bool OwnTrip(Run r){
  if(!Has<TravelPurpose>(r.driver))return false;
  var trip=Read<TravelPurpose>(r.driver);
  return DispatchRules.OwnTrip(trip.m_Purpose==Game.Citizens.Purpose.Traveling,trip.m_Data,r.id,r.order.Status==Delivery.Stage.InTransit);
 }
 bool SameRoute(Run r)=>r.car!=Entity.Null&&Unit(r)==r.car&&OwnTrip(r);
 Entity watching;
 void StopTracking(){
  if(watching==Entity.Null)return;
  var cam=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.orbitCameraController;
  if(cam!=null&&cam.followedEntity==watching)cam.followedEntity=Entity.Null;
  watching=Entity.Null;
 }
 void Withdraw(Run r,Entity goal,bool picked){
  var c=r.driver;
  if(!Valid(c)||!EntityManager.HasBuffer<TripNeeded>(c))return;
  var queue=EntityManager.GetBuffer<TripNeeded>(c);
  bool removed=false;
  for(int z=queue.Length-1;z>=0;z--){
   var req=queue[z];
   if(!DispatchRules.RemoveRequest(req.m_TargetAgent==goal,req.m_Purpose==Game.Citizens.Purpose.Traveling,req.m_Data,r.id,picked))continue;
   queue.RemoveAt(z);removed=true;
  }
  var v=r.reserved;
  if(v==Entity.Null||!Has<CarKeeper>(c)||!Has<Game.Vehicles.PersonalCar>(v))return;
  var car=Read<Game.Vehicles.PersonalCar>(v);
  bool pair=EntityManager.IsComponentEnabled<CarKeeper>(c)&&Read<CarKeeper>(c).m_Car==v&&car.m_Keeper==c;
  bool idle=queue.Length==0&&!Has<Target>(c)&&!Has<TravelPurpose>(c)&&Inside(c,Site(r.earner));
  if(!DispatchRules.ReleaseReservation(removed,picked||r.observed,idle,Has<ParkedCar>(v),pair))return;
  car.m_Keeper=Entity.Null;
  EntityManager.SetComponentData(v,car);
  EntityManager.SetComponentData(c,new CarKeeper{m_Car=Entity.Null});
  EntityManager.SetComponentEnabled<CarKeeper>(c,false);
 }
 void Track(int index){
  var r=active[index];var q=r.order.Terms;int elapsed=Elapsed(r);
  bool picked=r.order.Status==Delivery.Stage.InTransit;
  Entity goal=picked?r.place:r.shop.site;
  bool recipient=r.hotel?Has<TouristHousehold>(r.payer)&&Site(Read<TouristHousehold>(r.payer).m_Hotel)==r.place:Site(r.payer)==r.place;
  string reason=null;
  if(!Has<HouseholdMember>(r.customer)||Read<HouseholdMember>(r.customer).m_Household!=r.payer||!Valid(r.driver)||!Valid(r.customer)||!Valid(r.shop.company)||!Valid(r.app.owner)||!Valid(r.place)||!Valid(r.shop.site)||Site(r.shop.company)!=r.shop.site||!recipient)reason="Address or participant unavailable";
  else if(!Has<HouseholdMember>(r.driver)||Read<HouseholdMember>(r.driver).m_Household!=r.earner||Has<HealthProblem>(r.driver))reason="Courier unavailable";
  else if(Has<TravelPurpose>(r.driver)&&!OwnTrip(r))reason="Another trip took priority";
  else if(elapsed>q.Minutes+120)reason=picked?"Drop-off timed out":"Pickup timed out";
  if(OwnTrip(r))r.observed=true;
  var unit=Unit(r);
  if(r.car!=Entity.Null&&watching==r.car&&(unit!=r.car||reason!=null||Inside(r.driver,goal)))StopTracking();
  r.car=unit;
  bool entered=Inside(r.driver,goal);
  if(reason==null&&!entered){
   r.phase=unit==Entity.Null?"Waiting for route":Has<Game.Vehicles.Bicycle>(unit)?"Cycling":Has<Game.Vehicles.PersonalCar>(unit)?"Driving":"On foot / other";
   if(OwnTrip(r)&&Has<Pos>(unit)&&(Has<Game.Vehicles.Bicycle>(unit)||Has<Game.Vehicles.PersonalCar>(unit))){
    var point=At(unit);
    if(DispatchRules.Moved(r.sampled==unit,Vector3.Distance(point,r.rideStart))){
     r.moved=true;r.ride=r.phase;
    }else if(r.sampled!=unit){r.sampled=unit;r.rideStart=point;}
   }else r.sampled=Entity.Null;
   if(frame-r.legStart>2185&&Free(r.driver)&&Has<CurrentBuilding>(r.driver))reason="Trip ended elsewhere";
   else return;
  }
  if(reason==null&&!picked){
   r.phase="At restaurant";
   if(!r.observed){r.phase="Pickup unverified";return;}

   if(!Free(r.driver))return;
   if(OnShift(r.driver))reason="Courier shift started or employment changed";
   else if(!r.order.Pickup(false,r.cost,3))reason="Pickup rejected";
   else if(!Send(r.driver,r.shop.site,r.place,r.id,true))reason="Customer trip rejected";
   else{r.pickup=Clock+" ("+r.ride+")";r.ride="No vehicle observed";r.moved=false;r.sampled=Entity.Null;r.observed=false;r.legStart=frame;r.phase="Drop-off requested";r.goal=At(r.place);Note(log,Clock+"   #"+r.id+"   Pickup visit at "+r.shop.title);return;}
  }
  bool arrived=DispatchRules.CanComplete(picked&&r.observed,entered,Inside(r.customer,r.place),reason==null);
  if(reason==null&&!arrived)reason=r.observed?"Customer left the building":"Unverified delivery trip";
  int stars=elapsed>q.Minutes+10?2:elapsed>q.Minutes?3:5;
  if(arrived&&r.requireRide&&!r.moved){reason="Vehicle movement unverified after pickup";arrived=false;}
  if(arrived&&r.live&&!transfer){reason="Live payments disabled";arrived=false;}
  if(arrived&&r.live&&Stock(r.shop.company)<1){reason="Meal out of stock";arrived=false;}
  if(!arrived||!Valid(r.place)||!Valid(r.payer)||!Valid(r.driver)||!Valid(r.app.owner)||!Valid(r.shop.company)||!r.order.Arrive(r.place.Index,stars,()=>!r.live||Pay(r))){
   active.RemoveAt(index);r.order.Cancel();
   Withdraw(r,goal,picked);
   failed++;r.app.failed++;Note(log,"#"+r.id+" cancelled • "+(reason??"Settlement declined")+"");
   unhappy[r.payer]=r.app;return;
  }
  active.RemoveAt(index);completed++;if(r.hotel)hotels++;
  r.app.minutes+=elapsed;r.app.profit+=DispatchRules.PaidMargin(r.live,q.Margin);
  if(r.live){wages.TryGetValue(r.driver,out int earned);wages[r.driver]=earned+(int)q.Driver-r.cost;}
  string settlement=r.live?"1 meal • ₡"+q.Price+" paid":"Preview • no transfer";
  receipts.Insert(0,"#"+r.id+"   "+r.label+"   •   "+settlement+"\n"+r.shop.title+" "+r.pickup+" → "+r.address+" "+Clock+" ("+r.ride+")");
  if(receipts.Count>100)receipts.RemoveAt(100);
  if(!r.live){Note(log,"#"+r.id+"   Preview arrival • no transfer");return;}
  if(stars<=2)unhappy[r.payer]=r.app;else if(unhappy.TryGetValue(r.payer,out var priorBad)&&priorBad==r.app)unhappy.Remove(r.payer);
  Note(log,"#"+r.id+"  "+r.app.p.Brand+" • "+r.address+" • "+elapsed+" min • "+settlement);
  string key=r.app.p.Brand+(stars<4?"Late":r.hotel?"Hotel":"Good");
  Note(reviews,"#"+r.id+"   "+Label(r.customer)+"   "+stars+"/5   "+r.shop.title+" • "+elapsed+" min • "+r.app.p.Brand);
  if(social&&(chirped==0||frame-chirped>16384)&&Valid(r.customer))Publish(key,r.customer);
 }
 bool CanPay(Quote q,Entity buyer,Entity shop,Entity courier,Entity owner,out Entity[] ids,out int[] delta){
  if(!DispatchRules.Plan(q,buyer,shop,courier,owner,out ids,out delta))return false;
  for(int i=0;i<ids.Length;i++){
   var e=ids[i];
   if(!Valid(e)||!EntityManager.HasBuffer<Money>(e)||!DispatchRules.CanChange(Cash(e),delta[i]))return false;
  }
  return Has<Household>(buyer)&&Read<Household>(buyer).m_Resources<int.MaxValue&&Stock(shop)>0;
 }
 bool Pay(Run r){
  if(!CanPay(r.order.Terms,r.payer,r.shop.company,r.earner,r.app.owner,out var ids,out var delta))return false;
  int Balance(int slot)=>slot==0?Stock(r.shop.company):slot==1?Read<Household>(r.payer).m_Resources:Cash(ids[slot-2]);
  void Change(int slot,int amount){
   if(slot==1){
    var household=Read<Household>(r.payer);
    household.m_Resources=checked(household.m_Resources+amount);
    EntityManager.SetComponentData(r.payer,household);return;
   }
   Entity account=slot==0?r.shop.company:ids[slot-2];
   Game.Economy.EconomyUtils.AddResources(slot==0?Goods.Meals:Goods.Money,amount,EntityManager.GetBuffer<Money>(account));
  }
  if(!DispatchRules.Transfer(delta,Balance,Change))return false;
  paid++;return true;
 }
 Dictionary<string,string> messages=new Dictionary<string,string>();
 void RegisterPosts(){
  foreach(string b in brands){
   messages[b+"Good"]="Dinner arrived on time. I'd order from "+b+" again.";
   messages[b+"Hotel"]="Just checked in and "+b+" already dropped off dinner!";
   messages[b+"Late"]="Still hungry after that wait. Trying another app next time, "+b+".";
  }
  try{
   var lm=GameManager.instance.localizationManager;
   var dict=new Dictionary<string,string>();
   foreach(var pair in messages){string id="CityFlavours.MESSAGE["+pair.Key+"]";dict[id+":0"]=pair.Value;}
   lm.AddSource(lm.activeLocaleId,new MemorySource(dict));
   foreach(var pair in messages){
    var p=PrefabBase.Create<CitizenChirpPrefab>("CityFlavours_"+pair.Key);
    p.AddComponent<RandomLocalization>().m_LocalizationID="CityFlavours.MESSAGE["+pair.Key+"]";
    if(prefabs.AddPrefab(p))posts[pair.Key]=p;
   }
  }catch(Exception e){social=false;Note(log,"Chirper unavailable: "+e.Message);Debug.LogWarning(e);}
 }
 void Publish(string key,Entity sender){
  try{
   if(!posts.TryGetValue(key,out var post)||!prefabs.TryGetEntity(post,out Entity pe)||!Has<ChirpData>(pe))return;
   var archetype=Read<ChirpData>(pe).m_Archetype;
   var entity=EntityManager.CreateEntity(archetype: archetype);
   EntityManager.SetComponentData(entity,new PrefabRef(pe));
   EntityManager.SetComponentData(entity,new Game.Triggers.Chirp(sender,frame));
   var b=EntityManager.GetBuffer<RandomLocalizationIndex>(entity);b.Clear();b.Add(new RandomLocalizationIndex{m_Index=0});
   chirped=frame;
  }catch(Exception e){social=false;Note(log,"Chirper stopped: "+e.Message);Debug.LogWarning(e);}
 }
 void Follow(Run r){
  if(!SameRoute(r))return;Entity car=r.car;
  var cam=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();
  if(cam?.orbitCameraController==null)return;
  watching=car;cam.orbitCameraController.followedEntity=car;cam.activeCameraController=cam.orbitCameraController;
 }
 bool open,dispatchEnabled=true,onlyLate; int focusOrder;
 int page,selected,kitchenPage;
 Rect box=new Rect(54,90,878,532);
 Vector2 scroll;
 GUIStyle normal,headline,button;
 static string[] tabs={"Market","Companies","Offers","Orders","Drivers","Tourism","Districts","Reviews","Activity","Settings","Restaurants","History"};
 static Color ColorOf(string s){ColorUtility.TryParseHtmlString("#"+s,out Color c);return c;}
 static void Fill(Rect rect,string code){var c=GUI.color;GUI.color=ColorOf(code);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=c;}
 void Text(float x,float y,float w,string text,string color="E4F2FB",bool big=false,float height=28){
  var style=big?headline:normal;style.normal.textColor=ColorOf(color);
  GUI.Label(new Rect(x,y,w,height),text,style);
 }
 bool Button(float x,float y,float w,string text,bool on=false){
  var r=new Rect(x,y,w,29);Fill(r,on?"078CA9":"29435A");
  return GUI.Button(r,text,button);
 }

 Vector2 anchor,down,origin;
 bool loaded,moved;
 void SaveButton(){
  PlayerPrefs.SetFloat("CityFlavours.X",anchor.x);
  PlayerPrefs.SetFloat("CityFlavours.Y",anchor.y);
  PlayerPrefs.Save();
 }
 void Launcher(float w,float h){
  if(!loaded){anchor=new Vector2(PlayerPrefs.GetFloat("CityFlavours.X",16),PlayerPrefs.GetFloat("CityFlavours.Y",53));loaded=true;}
  var ev=UnityEngine.Event.current;
  int id=GUIUtility.GetControlID(614832,FocusType.Passive);
  anchor.x=Mathf.Clamp(anchor.x,0,w-147);anchor.y=Mathf.Clamp(anchor.y,0,h-33);
  var r=new Rect(anchor.x,anchor.y,147,33);
  if(ev.type==EventType.MouseDown&&ev.button==0&&r.Contains(ev.mousePosition)&&(!open||!box.Contains(ev.mousePosition))){
   GUIUtility.hotControl=id;origin=anchor;down=ev.mousePosition;moved=false;ev.Use();
  }
  if(GUIUtility.hotControl==id){
   if(ev.type==EventType.MouseDrag){
    var d=ev.mousePosition-down;moved|=Tracking.Drag(d.sqrMagnitude);
    if(moved)anchor=new Vector2(Mathf.Clamp(origin.x+d.x,0,w-147),Mathf.Clamp(origin.y+d.y,0,h-33));
    ev.Use();
   }else if(ev.type==EventType.MouseUp){
    GUIUtility.hotControl=0;if(moved)SaveButton();else if(r.Contains(ev.mousePosition))open=!open;ev.Use();
   }
  }
  Fill(r,open?"08697D":"112433");Fill(new Rect(r.x,r.y,3,33),"35DBDB");
  for(int i=0;i<6;i++)Fill(new Rect(r.x+10+i%2*5,r.y+10+i/2*5,2,2),"86E4E6");
  GUI.Label(new Rect(r.x+18,r.y,126,33),"City Flavours",button);
 }
 public void Draw(){
  if(normal==null){
   normal=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,wordWrap=false,richText=false};
   headline=new GUIStyle(normal){fontSize=20,fontStyle=FontStyle.Bold};
   button=new GUIStyle(normal){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
   button.normal.textColor=Color.white;button.hover.textColor=Color.cyan;
  }
  var matrix=GUI.matrix;
  float scale=Mathf.Clamp(Math.Min(Screen.width/920f,Screen.height/620f),0.35f,1.12f);
  GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
  try{
   Launcher(Screen.width/scale,Screen.height/scale);
   if(!open)return;
   if(page==6 && Camera.main!=null){
    foreach(var j in active){
     var v=Camera.main.WorldToScreenPoint(j.goal);
     if(v.z<=0)continue;
     float x=v.x/scale-68,y=(Screen.height-v.y)/scale;
     Fill(new Rect(x,y,145,26),Elapsed(j)>j.order.Terms.Minutes?"A93631":"157459");
     Text(x+4,y,140,"#"+j.id+"  "+j.app.p.Brand);
    }
   }
   box.x=Mathf.Clamp(box.x,0,Math.Max(0,Screen.width/scale-box.width));
   box.y=Mathf.Clamp(box.y,0,Math.Max(0,Screen.height/scale-box.height));
   box=GUI.Window(614829,box,Window,"",GUIStyle.none);
  }finally{GUI.matrix=matrix;}
 }
 float content;
 void Window(int id){
  Fill(new Rect(0,0,878,532),"101D2CFC");
  Fill(new Rect(0,0,144,532),"0A1422");
  Fill(new Rect(0,0,878,3),"3AD5CD");
  Text(12,17,132,"City Flavours","E9FBFF",true);
  Text(163,15,220,tabs[page],"FFFFFF",true);
  Text(424,15,400,Clock+"     /     "+season+"     /     "+(snow?"Snow":rain?"Rain":"Dry")+"     /     "+(transfer?"Live payments":"Simulation"),"89D9DE");
  if(Button(832,14,32,"×"))open=false;
  int[] nav={0,1,2,3,4,10,5,6,7,8,11,9};
  for(int k=0;k<nav.Length;k++){
   int i=nav[k],y=62+k*35+(k/3)*9;
   var rect=new Rect(8,y,128,31);
   if(page==i||rect.Contains(UnityEngine.Event.current.mousePosition))Fill(rect,page==i?"164351":"1C3046");
   if(page==i)Fill(new Rect(8,y,3,31),"56F4D6");
   Text(21,y+1,113,tabs[i],page==i?"64F6E3":"C0CFE0");
   if(GUI.Button(rect,"",GUIStyle.none)){page=i;scroll=Vector2.zero;}
  }
  Text(20,495,120,"v0.2.5","7898AD");
  string[] keys={"Orders","Arrivals","In progress","Cancelled","Paid meals"};
  int[] values={issued,completed,active.Count,failed,paid};
  string[] accents={"D3E6FA","6BE1AF","63DFFF","FF9B81","C1A5FF"};
  for(int i=0;i<5;i++){
   int x=162+i*140;
   Fill(new Rect(x,56,132,64),"1D3045");
   Text(x+12,60,110,keys[i],"ABC2D7");Text(x+12,86,112,values[i].ToString("N0"),accents[i],true);
  }
  scroll=GUI.BeginScrollView(new Rect(160,135,716,348),scroll,new Rect(0,0,693,Math.Max(348,content)));
  try{Page();}finally{GUI.EndScrollView();}
  Fill(new Rect(160,490,698,1),"2B4154");
  Text(164,497,695,status,broken?"FF8F82":"99B4C9");
  GUI.DragWindow(new Rect(0,0,815,48));
 }
 void Page(){
  int y=0;
  void Row(string s,string color="E4F2FB"){
   if(y%66==0)Fill(new Rect(0,y,691,32),"16283B");
   var style=new GUIStyle(normal){wordWrap=true};
   float h=Math.Max(30,style.CalcHeight(new GUIContent(s),668)+5);
   style.normal.textColor=ColorOf(color);GUI.Label(new Rect(10,y,668,h),s,style);y+=(int)h+3;
  }
  try{
  if(page==0){
   Text(5,y,140,"Platform");Text(177,y,105,"Share");Text(288,y,100,"Rating");Text(409,y,125,"Avg. time");Text(565,y,120,"Paid margin");y+=34;
   foreach(var a in apps.OrderByDescending(a=>a.p.Delivered)){
    int n=a.p.Delivered;
    if(Button(3,y,144,a.p.Brand)){selected=apps.IndexOf(a);page=1;scroll=Vector2.zero;}
    string c=colors[Array.IndexOf(brands,a.p.Brand)];
    Fill(new Rect(177,y+26,82,3),"29435A");if(completed>0)Fill(new Rect(177,y+26,82f*n/completed,3),c);Text(177,y,90,completed==0?"—":(100f*n/completed).ToString("0.0")+"%",c);
    Text(288,y,92,n==0?"—":a.p.Rating.ToString("0.0"),"FFC750");
    Text(409,y,120,n==0?"—":(a.minutes/(float)n).ToString("0.0")+" min");
    Text(565,y,115,"₡"+a.profit,a.profit<0?"FF9285":"92E482");y+=34;
   }
   Row("Share, rating and time include previews. Paid margin includes live orders only.","79DCCB");
   Row(kitchens.Count+" restaurants    /    "+failed+" cancellations    /    "+switches+" switches    /    "+paid+" cash payments");
   y+=7;
   int overdue=active.Count(r=>Elapsed(r)>r.order.Terms.Minutes);
   if(Button(4,y,218,"Open orders  •  "+active.Count)){page=3;scroll=Vector2.zero;onlyLate=false;}
   if(Button(231,y,218,"Running late  •  "+overdue)){page=3;scroll=Vector2.zero;onlyLate=true;}
   if(Button(458,y,218,"View activity")){page=8;scroll=Vector2.zero;}
   y+=40;Row("Latest activity","7CDCD7");foreach(var item in log.Take(3))Row(item);
  }else if(page==1){
   if(apps.Count==0){Row("No eligible companies yet");return;}
   selected=Math.Min(selected,apps.Count-1);
   var a=apps[selected];Row(a.p.Brand+"   /   "+a.name,colors[Array.IndexOf(brands,a.p.Brand)]);
   Row("Arrivals    "+a.p.Delivered+"       Cancelled    "+a.failed+"       Active    "+active.Count(r=>r.app==a));
   Row("Model reserve    ₡"+a.p.Reserve+"        Paid platform margin    ₡"+a.profit);
   Row("Discount    "+a.p.Discount.ToString("P0")+"        Last review share    "+a.share.ToString("P1"));
   Row("Owner balance    ₡"+Cash(a.owner).ToString("N0")+"        Opening model reserve    ₡500");
   if(Button(4,y,190,"Next company"))selected=(selected+1)%apps.Count;
  }else if(page==2){
   Row("Last comparison   /   same ₡20 meal, including fees and promotions","70E0FF");
   if(comparison.Length==0)Row("The first order will show all price and time estimates here.");else foreach(var s in comparison.Split('\n'))Row(s);
   Row(switches+" customers changed platform this session");
   foreach(var a in apps)Row(a.p.Brand+"     "+a.p.Discount.ToString("P0")+" off");
  }else if(page==3){
   if(Button(0,0,135,"All orders",!onlyLate))onlyLate=false;
   if(Button(144,0,128,"Late only",onlyLate))onlyLate=true;
   Text(290,0,396,active.Count(r=>r.order.Status==Delivery.Stage.Accepted)+" to collect    /    "+active.Count(r=>r.order.Status==Delivery.Stage.InTransit)+" out for delivery","93DCD9");
   y=40;
   var list=active.Where(r=>!onlyLate||Elapsed(r)>r.order.Terms.Minutes).ToArray();
   if(list.Length==0)Row(onlyLate?"No late orders":diagnostic);
   foreach(var r in list){
    bool picked=r.order.Status==Delivery.Stage.InTransit;
    bool expand=focusOrder==r.id;
    int diff=r.order.Terms.Minutes-Elapsed(r);
    string tint=colors[Array.IndexOf(brands,r.app.p.Brand)];
    int height=expand?205:144;
    Fill(new Rect(0,y,690,height),"182D42");Fill(new Rect(0,y,4,height),tint);
    Text(15,y+5,205,"#"+r.id+"    "+r.app.p.Brand,tint,true);
    Text(235,y+5,230,picked?"OUT FOR DELIVERY":"TO RESTAURANT",picked?"60E5BA":"FFCE86");
    Text(490,y+5,193,diff<0?-diff+" min late":diff+" min remaining",diff<0?"FF9885":"CEE8FA");
    for(int k=0;k<3;k++)Fill(new Rect(15+k*220,y+40,213,3),k==0||picked&&k==1?tint:"34516B");
    Text(15,y+47,326,"1   "+r.shop.title,picked?"83DCC9":"FFFFFF");
    Text(346,y+47,328,"2   "+r.address);
    Text(15,y+74,655,r.label+"    /    "+r.phase+"    /    "+r.area+"    /    "+(r.hotel?"Hotel":"Home"),"B0CBDF");
    Text(15,y+107,270,"₡"+r.order.Terms.Price.ToString("N0")+"   •   "+Elapsed(r)+" min elapsed");
    if(Button(307,y+106,153,expand?"Hide details":"Details"))focusOrder=expand?0:r.id;
    if(SameRoute(r)){if(Button(472,y+106,200,watching==r.car?"Stop following":"Follow courier",watching==r.car)){if(watching==r.car)StopTracking();else Follow(r);}}
    else Text(480,y+106,200,"Waiting for movement","A8BECE");
    if(expand){
     Text(15,y+143,655,"Customer   "+Label(r.customer)+"     /     Pickup   "+Address(r.shop.site));
     var q=r.order.Terms;
     Text(15,y+170,655,"Restaurant ₡"+q.Restaurant+"    •    Courier ₡"+q.Driver+"    •    Platform ₡"+q.Margin+"    •    "+(transfer&&r.live?"Live":"Model"),"8BE5CD");
    }
    y+=height+12;
   }
  }else if(page==4){
   Row(sampledHomes+" homes checked   /   "+available+" eligible couriers found   /   "+vehicles+" homes in pool");
   foreach(var r in active)Row(r.label+"    /    "+r.app.p.Brand+"    /    "+r.phase+"    /    #"+r.id);
   Row("Off-shift estimates   /   net earnings after estimated travel costs","73D3FF");
   foreach(var pair in wages.OrderByDescending(x=>x.Value).Take(30))Row(Label(pair.Key)+"      ₡"+pair.Value);
  }else if(page==5){
   Row("Season    "+season+"      Tourist households    "+travelers);
   Row(hotelSites.Count+" occupied hotel sites    /    "+guests.Count+" eligible households at last scan    /    "+hotels+" arrivals");
   Row("Hotel guests must be present when the courier arrives.");
   foreach(var r in active.Where(r=>r.hotel))Row("#"+r.id+"    "+r.address+"    "+r.app.p.Brand);
  }else if(page==6){
   Row("Traffic flow reading    "+flow+"     /    active deliveries by destination");
   foreach(var g in active.GroupBy(j=>j.area)){
    int late=g.Count(j=>Elapsed(j)>j.order.Terms.Minutes);
    Row(g.Key+"      "+g.Count()+" active      "+late+" late",late>0?"FF9378":"75E2BF");
   }
  }else if(page==7||page==8){
   var list=page==7?reviews:log;
   if(list.Count==0)Row("Waiting for city activity");
   foreach(string line in list)Row(line);
  }else if(page==10){
   int last=DispatchRules.LastPage(kitchens.Count);
   kitchenPage=Math.Min(kitchenPage,last);
   if(last>0){
    if(Button(0,y,130,"Previous")){kitchenPage=Math.Max(0,kitchenPage-1);scroll=Vector2.zero;}
    Text(155,y,380,"Page "+(kitchenPage+1)+" of "+(last+1)+"    /    "+kitchens.Count+" restaurants");
    if(Button(548,y,130,"Next")){kitchenPage=Math.Min(last,kitchenPage+1);scroll=Vector2.zero;}
    y+=36;
   }
   if(kitchens.Count==0)Row("No meal producers found");
   Text(8,y,310,"Restaurant");Text(321,y,135,"Staff");Text(447,y,225,"Load / est. capacity");y+=35;
   foreach(var s in kitchens.OrderByDescending(x=>x.size).ThenBy(x=>x.company.Index).Skip(kitchenPage*35).Take(35))
    {
    int n=active.Count(j=>j.shop.company==s.company),cap=Math.Max(1,s.size/2);
    Text(8,y,306,s.title);Text(321,y,100,s.size.ToString());Text(447,y,78,n+" / "+cap);
    Fill(new Rect(525,y+12,135,6),"29435A");Fill(new Rect(525,y+12,135*Math.Min(1,n/(float)cap),6),n>=cap?"FFAF67":"52DBBD");y+=34;
   }
  }else if(page==11){
   Row("Arrival receipts   /   "+paid+" paid meals   /   "+(completed-paid)+" previews","65E5CC");
   foreach(var line in receipts)Row(line);
   Row("Hourly arrivals including previews");
   if(history.Count==0)Row("Closed hours appear after the first active hour ends.");
   foreach(var h in history)Row(h);
  }else{
   if(Button(4,y,340,dispatchEnabled?"Pause new orders":"Resume new orders",dispatchEnabled))dispatchEnabled=!dispatchEnabled;y+=38;
   if(Button(4,y,340,strict?"Vehicle check on":"Vehicle check off",strict))strict=!strict;y+=38;
   Row("New orders only. When on, the drop-off trip must show driving or cycling.");
   Row("Live orders transfer meals and money. Use a separate test save.","FFC177");
   if(Button(4,y,340,transfer?"Disable live payments":"Enable live payments",transfer))transfer=!transfer;
   y+=38;
   if(Button(4,y,340,social?"Chirper enabled":"Chirper disabled",social))social=!social;
   y+=38;
   if(Button(4,y,340,"Reset launcher position")){anchor=new Vector2(16,53);SaveButton();}y+=38;Row("Vehicle access required. The game can still choose walking.");
   Row("Session statistics reset on load. Money changes persist if you save.");
   Row("Registered message templates    "+posts.Count+"      Latest post frame    "+chirped);
  }
 
  }finally{content=y+42;}
 }
}}
