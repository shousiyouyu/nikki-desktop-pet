using System;
using System.Collections.Generic;
using System.Linq;

// Minute buckets retain counts, never typed text. Clock hours and mouse clicks are unrelated.
internal sealed class InputRateCounter
{
 readonly SortedDictionary<long,long> minutes=new SortedDictionary<long,long>();
 readonly Queue<long> recentKeys=new Queue<long>();
 static long Minute(DateTime utc){return utc.Ticks/TimeSpan.TicksPerMinute;}
 void Prune(DateTime utc)
 {
  long current=Minute(utc);
  foreach(long key in minutes.Keys.Where(m=>m<=current-60||m>current).ToArray())minutes.Remove(key);
  long cutoff=utc.Ticks-TimeSpan.TicksPerMinute;
  while(recentKeys.Count>0&&recentKeys.Peek()<=cutoff)recentKeys.Dequeue();
 }
 public void Add(DateTime utc){Prune(utc);long minute=Minute(utc),value;minutes.TryGetValue(minute,out value);minutes[minute]=value+1;recentKeys.Enqueue(utc.Ticks);}
 public void Restore(long minute,long count,DateTime utc){long current=Minute(utc);if(count>=0&&minute>current-60&&minute<=current)minutes[minute]=count;}
 public long Count(DateTime utc){Prune(utc);return minutes.Values.Sum();}
 public long CountLastMinute(DateTime utc){Prune(utc);return recentKeys.Count;}
 public KeyValuePair<long,long>[] Snapshot(DateTime utc){Prune(utc);return minutes.ToArray();}
 public static bool IsFast(long count,int threshold){return count>Math.Max(1,threshold);}
}
