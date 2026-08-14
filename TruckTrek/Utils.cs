using System;
using System.Collections.Generic;

namespace TruckTrek;

class  Utils
{
    public static void Log(string msg)
    {
        Mafi.Log.Info(msg);
    }

    public static void Exception(Exception ex, string msg)
    {
        Mafi.Log.Exception(ex, msg);
    }
}

public static class MyExtensions
{
    public static IEnumerable<Tuple<T, T>> ZipWithNext<T>(this IEnumerable<T> enumerable)
    {
        var iter = enumerable.GetEnumerator();
        if (iter.MoveNext())
        {
            var last = iter.Current;
            while (iter.MoveNext())
            {   
                yield return new Tuple<T, T>(last, iter.Current);
                last = iter.Current;
            }
        }
    }
}