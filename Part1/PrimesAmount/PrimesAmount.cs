using System.Threading;
using System.Collections.Concurrent;

namespace async_tests{



    public class PrimesAmount
    {
        private readonly int border;
        private int? count = null;   // FIX: null = "ещё не считали", чтобы 0 простых чисел не путался с "не посчитано"

        public PrimesAmount(int pborder)
        {
            if (pborder > 0)   // FIX: раньше проверялось поле border (оно всегда 0), а не параметр
                border=pborder;
            else throw new ArgumentException("parameter should be a natural number");

        }

        public int Count
        {
            get
            {
                if(count.HasValue)
                    return count.Value;
                else
                    throw new Exception("count is not set"); 
            }
        }
        public int Border => border;


        public  ConcurrentQueue<int> CountPrimesAmount ( PrimeService pService )
        {
           ArgumentNullException.ThrowIfNull(pService);   // FIX: раньше падал NullReferenceException из finally
           ConcurrentQueue<int> primes = new();
            
            if( border>1 )
            {
                try{
                    Parallel.For(2, border,  i =>
                {
                    if(pService.CheckIsPrime(i))
                        
                        primes.Enqueue(i);
                });
                }

                catch(Exception e)
                {
                    primes.Clear();//TODO
                }


                finally
                {
                    pService.ClearCache();
                }
                
            }     
            
            count = primes.Count;   // FIX: раньше count нигде не присваивался, и Count всегда бросал исключение
            return primes;

        }



    }




}
