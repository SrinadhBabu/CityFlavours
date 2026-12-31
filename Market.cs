using System;
using System.Linq;
using System.Collections.Generic;

namespace CityFlavours
{
    // The adapter supplies stable IDs of existing entities and route estimates.
    public sealed class Platform
    {
        public readonly string Brand;
        public long Owner { get; internal set; }
        public decimal Reserve { get; private set; }
        public decimal Discount { get; private set; }
        public decimal Rating { get; private set; } = 4;
        public int Delivered { get; private set; }
        public Platform(string brand, long owner, decimal capital)
        {
            if (owner <= 0 || capital < 0 || string.IsNullOrWhiteSpace(brand))
                throw new ArgumentException();
            Brand = brand;
            Owner = owner;
            Reserve = capital;
        }

        public void ReviewMarket(decimal previousShare, decimal share, decimal rivalDiscount)
        {
            Discount = Reserve < 100 ? 0 : share < previousShare ?
                Math.Min(.35m, Math.Max(Discount, rivalDiscount) + .05m) :
                Math.Max(0, Discount - .05m);
        }

        public Quote Offer(decimal meal, decimal fees, decimal pay, int preparation, int route, int delay)
        {
            if (meal <= 0 || fees < 0 || pay < 0 || preparation < 0 || route <= 0 || delay < 0)
                throw new ArgumentOutOfRangeException();
            return new Quote(this, Math.Round(meal * (1 - Discount) + fees, 2),
                Math.Round(meal * .80m, 2), pay, checked(preparation + route + delay));
        }

        internal bool Close(Quote quote, int stars)
        {
            if (Reserve + quote.Margin < 0 || stars < 1 || stars > 5) return false;
            Reserve += quote.Margin;
            Rating = (Rating * (Delivered + 5) + stars) / (Delivered + 6);
            Delivered++;
            return true;
        }
    }

    public sealed class Quote
    {
        public readonly Platform Provider;
        public readonly decimal Price, Restaurant, Driver;
        public readonly int Minutes;
        public decimal Margin => Price - Restaurant - Driver;
        internal Quote(Platform provider, decimal price, decimal restaurant, decimal driver, int minutes)
        {
            Provider = provider;
            Price = price;
            Restaurant = restaurant;
            Driver = driver;
            Minutes = minutes;
        }
        public static Quote Choose(IEnumerable<Quote> offers, decimal budget,
            decimal timeValue, Func<Platform,decimal> experiencePenalty)
        {
            return offers.Where(q => q.Price <= budget && q.Provider.Reserve + q.Margin >= 0)
                .OrderBy(q => q.Price + timeValue * q.Minutes + (5 - q.Provider.Rating) * 2
                    + experiencePenalty(q.Provider)).FirstOrDefault();
        }
    }

    public sealed class Delivery
    {
        public enum Stage { Accepted, InTransit, Cancelled, Delivered }
        public Stage Status { get; private set; }
        public readonly long Citizen, Vehicle, Destination;
        public readonly Quote Terms;
        public Delivery(Quote terms, long citizen, long vehicle, long destination)
        {
            if (citizen <= 0 || vehicle < 0 || destination <= 0) throw new ArgumentException();
            Terms = terms ?? throw new ArgumentNullException();
            Citizen = citizen;
            Vehicle = vehicle;
            Destination = destination;
        }
        public bool Pickup(bool onMainShift, decimal travelCost, decimal minimumNet)
        {
            if (Status != Stage.Accepted || onMainShift || travelCost < 0 ||
                Terms.Driver - travelCost < minimumNet) return false;
            Status = Stage.InTransit;
            return true;
        }
        public bool Cancel()
        {
            if (Status != Stage.Accepted && Status != Stage.InTransit) return false;
            Status = Stage.Cancelled;
            return true;
        }
        public bool Arrive(long location, int stars, Func<bool> settle = null)
        {
            if (Status != Stage.InTransit || location != Destination ||
                stars < 1 || stars > 5 || Terms.Provider.Reserve + Terms.Margin < 0 ||
                (settle != null && !settle()) || !Terms.Provider.Close(Terms, stars)) return false;
            Status = Stage.Delivered;
            return true;
        }
    }
}
namespace CityFlavours {
 public static class Tracking {
  public static bool CanFollow(bool targetMatches,bool sameKeeper,bool parked)=>targetMatches&&sameKeeper&&!parked;
  public static bool IsDrop(bool entered,bool recipientPresent)=>entered&&recipientPresent;
  public static bool Drag(float squared)=>squared>=16;
 }
}
namespace CityFlavours {
 public static class DispatchRules {
  public static bool OnShift(float hour,bool day,bool evening)
   =>day?hour>=6&&hour<17:evening?hour>=13&&hour<23:hour>=20||hour<7;
  public static bool Available(bool correctHousehold,bool traveling,bool targeted,bool queued)
   =>correctHousehold&&!traveling&&!targeted&&!queued;
  public static int LastPage(int count)=>Math.Max(0,count-1)/35;
  public static int GuestIndex(int round,int slot,int count){
   if(round<0||slot<0||slot>=8||slot>=count||round%3!=0)return -1;
   return (int)(((long)(round/3)*8+slot)%count);
  }
  public static bool RemoveRequest(bool matchingTarget,bool traveling,int marker,int id,bool drop)
   =>matchingTarget&&OwnTrip(traveling,marker,id,drop);
  public static bool ReleaseReservation(bool withdrawn,bool started,bool idle,bool parked,bool samePair)
   =>withdrawn&&!started&&idle&&parked&&samePair;
  public static decimal PaidMargin(bool live,decimal margin)=>live?margin:0m;
  public static bool Moved(bool sameVehicle,float metres)=>sameVehicle&&metres>=3f;
  // Slots 0 and 1 are restaurant stock and household resources. Remaining slots are cash.
  public static bool Transfer(int[] cash,Func<int,int> read,Action<int,int> change){
   if(cash==null||cash.Length<3||cash.Sum(v=>(long)v)!=0)return false;
   var delta=new int[cash.Length+2];delta[0]=-1;delta[1]=1;cash.CopyTo(delta,2);
   var before=new int[delta.Length];
   for(int i=0;i<delta.Length;i++){
    before[i]=read(i);
    if(!CanChange(before[i],delta[i]))return false;
   }
   bool verified=false;
   try{
    for(int i=0;i<delta.Length;i++)if(delta[i]!=0)change(i,delta[i]);
    for(int i=0;i<delta.Length;i++)if(read(i)!=before[i]+delta[i])return false;
    verified=true;return true;
   }finally{
    if(!verified){
     var errors=new List<Exception>();
     for(int i=delta.Length-1;i>=0;i--){
      try{
       int diff=checked(before[i]-read(i));
       if(diff!=0)change(i,diff);
       if(read(i)!=before[i])throw new InvalidOperationException("Balance restore failed at slot "+i);
      }catch(Exception ex){errors.Add(ex);}
     }
     if(errors.Count!=0)throw new AggregateException("Settlement rollback failed",errors);
    }
   }
  }
  public static bool Plan<T>(Quote q,T buyer,T shop,T courier,T owner,out T[] ids,out int[] delta){
   var eq=EqualityComparer<T>.Default;
   ids=new[]{buyer,shop,courier,owner};
   delta=new[]{-(int)q.Price,(int)q.Restaurant,(int)q.Driver,(int)q.Margin};
   if(eq.Equals(shop,owner)){
    ids=new[]{buyer,shop,courier};
    delta=new[]{delta[0],delta[1]+delta[3],delta[2]};
   }
   return ids.Distinct().Count()==ids.Length&&delta.Sum()==0;
  }
  public static int Token(int id,bool drop)=>0x43000000|((id&0x007fffff)<<1)|(drop?1:0);
  public static bool OwnTrip(bool traveling,int marker,int id,bool drop)=>traveling&&marker==Token(id,drop);
  public static bool CanChange(int cash,int delta)=> (delta>=0||(long)cash+delta>=0)&&(long)cash+delta<=int.MaxValue;
  public static bool CanComplete(bool picked,bool entered,bool atHome,bool valid)=>picked&&entered&&atHome&&valid;
 }
}
