//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;

namespace AngouriMath.Functions
{
    internal static partial class Patterns
    {
        /// <remarks>
        /// Only for an exponent known to be a whole number from 1 on, by its value or by the facts in scope:
        /// <c>phi(2 ^ 0)</c> is 1, where <c>2 ^ (0 - 1) * 1</c> is 1/2.
        /// https://github.com/asc-community/AngouriMath/issues/3179
        /// </remarks>
        [AddressableRules]
        internal static Entity PhiFunctionRules(Entity x) => x switch
        {
            Phif(Powf(Integer prime, var variable)) when Primes.IsPrime(prime.EInteger) is true && Boolean.QuantifierFacts.IsWholeAndNotNegative(variable - 1) => new Powf(prime, variable - 1) * (prime - 1), 
            _ => x
        };
    }
}
