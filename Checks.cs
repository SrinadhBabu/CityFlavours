using System;
using CityFlavours;
int passed = 0;
void Check(bool result) { if (!result) throw new Exception("Failed check " + (passed + 1)); passed++; }
var a = new Platform("BiteRush",1,200);
var b = new Platform("DashDish",2,200);
b.ReviewMarket(.3m,.2m,.30m);
var fast = a.Offer(20,8,9,8,15,0);
var cheap = b.Offer(20,8,9,8,15,8);
var offers = new[]{fast,cheap};
Check(cheap.Price == 21 && cheap.Minutes == 31);
Check(Quote.Choose(offers,30,.1m,p=>0)==cheap);
Check(Quote.Choose(offers,30,1m,p=>0)==fast);
Check(Quote.Choose(offers,30,.1m,p=>p==b?10:0)==fast);
Check(Quote.Choose(offers,20,0,p=>0)==null);
var d = new Delivery(cheap,1,2,3);
Check(!d.Pickup(true,1,1));
Check(!d.Pickup(false,8,2));
Check(d.Pickup(false,2,3));
Check(!d.Arrive(4,4));
Check(d.Arrive(3,2));
Check(!d.Arrive(3,2));
Check(b.Reserve==196 && b.Rating<4 && b.Delivered==1);
Check(cheap.Price==cheap.Restaurant+cheap.Driver+b.Reserve-200);
var cancelled = new Delivery(fast,4,5,6);
Check(cancelled.Cancel() && !cancelled.Pickup(false,0,0) && a.Reserve==200);
Console.WriteLine(passed+" offline checks passed");
var cash=new Platform("FreshGo",3,100);
for(int i=0;i<12;i++)cash.ReviewMarket(1,0,1);
Check(cash.Discount==.35m);
for(int i=0;i<100;i++){
 var q=cash.Offer(20,3,6,5,8,i);
 Check(q.Price==16 && q.Minutes==13+i && q.Margin==-6);
 var run=new Delivery(q,1,2,3);
 Check(run.Pickup(false,1,2));
 Check(!run.Arrive(3,6));
 Check(run.Arrive(3,5)==(i<16));
 Check(cash.Reserve>=0);
}
Check(cash.Reserve==4 && cash.Delivered==16);
cash.ReviewMarket(1,0,1);
Check(cash.Discount==0);
Console.WriteLine(passed+" total offline assertions");
for(int i=0;i<8;i++)Check(Tracking.CanFollow((i&1)>0,(i&2)>0,(i&4)>0)==(i==3));
for(int i=0;i<4;i++)Check(Tracking.IsDrop((i&1)>0,(i&2)>0)==(i==3));
Check(!Tracking.Drag(15));Check(Tracking.Drag(16));
Console.WriteLine(passed+" including tracking and drag threshold");
var pickup=DispatchRules.Token(27,false);
var drop=DispatchRules.Token(27,true);
Check(DispatchRules.OwnTrip(true,pickup,27,false));
Check(!DispatchRules.OwnTrip(true,pickup,27,true));
Check(!DispatchRules.OwnTrip(true,drop,28,true));
Check(!DispatchRules.OwnTrip(false,drop,27,true));
Check(!DispatchRules.OwnTrip(true,0,27,true));
Check(DispatchRules.OwnTrip(true,drop,27,true));
for(int i=0;i<16;i++)Check(DispatchRules.CanComplete((i&1)>0,(i&2)>0,(i&4)>0,(i&8)>0)==(i==15));
Check(DispatchRules.CanChange(-216908,2));
Check(!DispatchRules.CanChange(-216908,-1));
Check(!DispatchRules.CanChange(int.MaxValue,1));
Check(!DispatchRules.CanChange(23,-24));
Check(DispatchRules.CanChange(24,-24));
var walk=new Delivery(fast,89,0,125);
Check(!walk.Arrive(125,5));
Check(walk.Pickup(false,2,3));
Check(!walk.Arrive(124,5));
Check(walk.Arrive(125,5));
Check(!walk.Arrive(125,5));
Console.WriteLine(passed+" assertions including two-leg trip markers and settlement");

var receipt=new Delivery(fast,91,0,123);
int calls=0, priorCount=fast.Provider.Delivered;
bool Commit(){calls++;return true;}
Check(!receipt.Arrive(123,5,Commit)&&calls==0);
Check(receipt.Pickup(false,1,3));
Check(!receipt.Arrive(222,5,Commit)&&calls==0);
Check(!receipt.Arrive(123,0,Commit)&&calls==0);
Check(!receipt.Arrive(123,5,()=>false)&&fast.Provider.Delivered==priorCount);
Check(receipt.Arrive(123,5,Commit)&&calls==1&&fast.Provider.Delivered==priorCount+1);
Check(!receipt.Arrive(123,5,Commit)&&calls==1);
Console.WriteLine(passed+" total assertions passed");
Check(!DispatchRules.Moved(false,100));
Check(!DispatchRules.Moved(true,0));
Check(!DispatchRules.Moved(true,2.99f));
Check(DispatchRules.Moved(true,3));
Check(DispatchRules.Plan(fast,1,2,3,2,out var ids,out var money));
Check(ids.Length==3&&money.Length==3&&money[1]==fast.Restaurant+fast.Margin);
Check(money[0]+money[1]+money[2]==0);
Check(!DispatchRules.Plan(fast,1,2,1,2,out _,out _));
Check(!DispatchRules.Plan(fast,1,2,3,1,out _,out _));
Check(DispatchRules.Plan(fast,1,2,3,4,out ids,out money)&&ids.Length==4&&money.Length==4);
Console.WriteLine(passed+" total including shared account and vehicle movement tests");
for(int mask=0;mask<32;mask++)
 Check(DispatchRules.ReleaseReservation((mask&1)!=0,(mask&2)!=0,(mask&4)!=0,(mask&8)!=0,(mask&16)!=0)==(mask==29));
Check(DispatchRules.RemoveRequest(true,true,pickup,27,false));
Check(!DispatchRules.RemoveRequest(false,true,pickup,27,false));
Check(!DispatchRules.RemoveRequest(true,false,pickup,27,false));
Check(!DispatchRules.RemoveRequest(true,true,pickup,28,false));
Check(!DispatchRules.RemoveRequest(true,true,pickup,27,true));
Check(DispatchRules.PaidMargin(false,3)==0);
Check(DispatchRules.PaidMargin(false,-4)==0);
Check(DispatchRules.PaidMargin(true,-4)==-4);
Check(DispatchRules.PaidMargin(true,3)==3);
Console.WriteLine(passed+" assertions passed including cancellation and paid margin");
var interrupted=new Delivery(fast,16,0,100);
Check(interrupted.Pickup(false,1,3)&&interrupted.Cancel());
Check(interrupted.Status==Delivery.Stage.Cancelled);
Check(!interrupted.Arrive(100,5,Commit)&&calls==1);
Check(!interrupted.Cancel()&&!receipt.Cancel());
Check(DispatchRules.GuestIndex(0,0,0)==-1);
Check(DispatchRules.GuestIndex(1,0,12)==-1);
Check(DispatchRules.GuestIndex(0,8,12)==-1);
Check(DispatchRules.GuestIndex(0,3,3)==-1);
foreach(int count in new[]{1,7,8,9,12,24,67,1457}){
 var seen=new System.Collections.Generic.HashSet<int>();
 for(int round=0;round<(count+7)/8;round++)
  for(int slot=0;slot<Math.Min(count,8);slot++)
   seen.Add(DispatchRules.GuestIndex(round*3,slot,count));
 Check(seen.Count==count&&!seen.Contains(-1));
}
Console.WriteLine(passed+" assertions passed including hotel rotation and interrupted orders");
for(int h=0;h<24;h++){
 Check(DispatchRules.OnShift(h,true,false)==(h>=6&&h<=16));
 Check(DispatchRules.OnShift(h,false,true)==(h>=13&&h<=22));
 Check(DispatchRules.OnShift(h,false,false)==(h<=6||h>=20));
}
for(int i=0;i<16;i++)
 Check(DispatchRules.Available((i&1)!=0,(i&2)!=0,(i&4)!=0,(i&8)!=0)==(i==1));
foreach(int size in new[]{0,1,34,35,36,70,71,1000})
 Check(DispatchRules.LastPage(size)==Math.Max(0,(int)Math.Ceiling(size/35.0)-1));
Console.WriteLine(passed+" total including schedules, household selection and restaurant pages");
foreach(var changes in new[]{new[]{-28,16,9,3},new[]{-28,19,9},new[]{-21,16,9,-4}}){
 int n=changes.Length+2;
 for(int fault=0;fault<n;fault++){
  foreach(bool throws in new[]{false,true}){
   int[] balances={3,6,100,40,50,20};
   bool injected=false,ok=false;
   try{
    ok=DispatchRules.Transfer(changes,i=>balances[i],(i,value)=>{
     if(i==fault&&!injected){
      injected=true;
      if(!throws)return;
      balances[i]+=value;
      throw new InvalidOperationException("test");
     }
     balances[i]+=value;
    });
   }catch(InvalidOperationException ex)when(throws&&ex.Message=="test"){}
   Check(injected&&!ok&&string.Join(",",balances)=="3,6,100,40,50,20");
  }
 }
 int[] ledger={3,6,100,40,50,20};
 Check(DispatchRules.Transfer(changes,i=>ledger[i],(i,value)=>ledger[i]+=value));
 Check(ledger[0]==2&&ledger[1]==7);
 for(int i=0;i<changes.Length;i++)Check(ledger[i+2]==new[]{100,40,50,20}[i]+changes[i]);
}
foreach(var balances in new[]{new[]{0,6,100,0,0},new[]{1,int.MaxValue,100,0,0},new[]{1,6,2,0,0}}){
 Check(!DispatchRules.Transfer(new[]{-28,19,9},i=>balances[i],(i,v)=>throw new Exception("Unexpected write")));
}
Console.WriteLine(passed+" total including verified settlement and rollback");
