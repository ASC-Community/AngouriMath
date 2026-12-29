//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using HonkSharp.Functional;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Boolean;

namespace AngouriMath.Functions
{
    internal static partial class Patterns
    {
        /// <remarks>Internal so the data form of this set asks the same question.</remarks>
        internal static bool IsLogic(Entity a)
            => a is Statement or Variable or Providedf;

        internal static bool IsLogic(Entity a, Entity b)
            => IsLogic(a) && IsLogic(b);

        internal static bool IsLogic(Entity a, Entity b, Entity c)
            => IsLogic(a, b) && IsLogic(c);

        [AddressableRules]
        internal static Entity BooleanRules(Entity x) => x switch
        {
            Impliesf(var ass, var other) when ass == False && IsLogic(other) => True.Provided(other.DomainCondition),
            Andf(Notf(var any1), Notf(var any2)) when IsLogic(any1, any2) => !(any1 | any2),
            Orf(Notf(var any1), Notf(var any2)) when IsLogic(any1, any2) => !(any1 & any2),
            // Excluded middle needs the proposition to have a truth value, which an order
            // comparison over the complex plane does not: `i < 0` is NaN, and answering True
            // there made Simplify disagree with substituting first.
            // https://github.com/asc-community/AngouriMath/issues/876
            Orf(Notf(var any1), var any1a) when any1 == any1a && IsLogic(any1) => True.Provided(TruthCondition(any1)),
            // The same law with the operands the other way round. `or` is commutative, so
            // leaving this out made the answer depend on which side the negation was written.
            Orf(var any1a, Notf(var any1)) when any1 == any1a && IsLogic(any1) => True.Provided(TruthCondition(any1)),
            Orf(Notf(var any1), var any2) when IsLogic(any1, any2) => any1.Implies(any2),
            Andf(var any1, var any1a) when any1 == any1a && IsLogic(any1) => any1,
            Orf(var any1, var any1a) when any1 == any1a && IsLogic(any1) => any1,
            Impliesf(var any1, var any1a) when any1 == any1a && IsLogic(any1) => True.Provided(TruthCondition(any1)),
            Xorf(var any1, var any1a) when any1 == any1a && IsLogic(any1) => False.Provided(any1.DomainCondition),
            Notf(Notf(var any1)) when IsLogic(any1) => any1,

            Orf(var any1, var any2) when (any1 == True || any2 == True) && IsLogic(any1, any2) => True.Provided(any1.DomainCondition).Provided(any2.DomainCondition),
            Andf(var any1, var any2) when (any1 == False || any2 == False) && IsLogic(any1, any2) => False.Provided(any1.DomainCondition).Provided(any2.DomainCondition),

            Orf(Andf(var any1, var any2), Andf(var any1a, var any3)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 & (any2 | any3),
            Andf(Orf(var any1, var any2), Orf(var any1a, var any3)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 | (any2 & any3),
            Orf(Andf(var any1, var any2), Andf(var any3, var any1a)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 & (any2 | any3),
            Andf(Orf(var any1, var any2), Orf(var any3, var any1a)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 | (any2 & any3),
            Orf(Andf(var any2, var any1), Andf(var any1a, var any3)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 & (any2 | any3),
            Andf(Orf(var any2, var any1), Orf(var any1a, var any3)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 | (any2 & any3),
            Orf(Andf(var any2, var any1), Andf(var any3, var any1a)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 & (any2 | any3),
            Andf(Orf(var any2, var any1), Orf(var any3, var any1a)) when any1 == any1a && IsLogic(any1, any2, any3) => any1 | (any2 & any3),

            Orf(var any1, Andf(var any1a, _)) when any1 == any1a && IsLogic(any1) => any1,
            Andf(var any1, Orf(var any1a, _)) when any1 == any1a && IsLogic(any1) => any1,

            Orf(var any1, Andf(Notf(var any1a), var any2)) when any1 == any1a && IsLogic(any1) => any1 | any2,
            Andf(var any1, Orf(Notf(var any1a), var any2)) when any1 == any1a && IsLogic(any1) => any1 & any2,
            Orf(var any1, Andf(var any1a, Notf(var any2))) when any1 == any1a && IsLogic(any1) => any1 | any2,
            Andf(var any1, Orf(var any1a, Notf(var any2))) when any1 == any1a && IsLogic(any1) => any1 & any2,
            Orf(Andf(Notf(var any1a), var any2), var any1) when any1 == any1a && IsLogic(any1) => any1 | any2,
            Andf(Orf(Notf(var any1a), var any2), var any1) when any1 == any1a && IsLogic(any1) => any1 & any2,
            Orf(Andf(var any1a, Notf(var any2)), var any1) when any1 == any1a && IsLogic(any1) => any1 | any2,
            Andf(Orf(var any1a, Notf(var any2)), var any1) when any1 == any1a && IsLogic(any1) => any1 & any2,

            //xor
            Orf(Andf(var any1a, Notf(var any1b)), Andf(var any2b, Notf(var any2a))) when any1a == any2a && any1b == any2b && IsLogic(any1a, any1b) => any1a ^ any1b,
            Orf(Andf(Notf(var any1b), var any1a), Andf(var any2b, Notf(var any2a))) when any1a == any2a && any1b == any2b && IsLogic(any1a, any1b) => any1a ^ any1b,
            Orf(Andf(var any1a, Notf(var any1b)), Andf(Notf(var any2a) ,var any2b)) when any1a == any2a && any1b == any2b && IsLogic(any1a, any1b) => any1a ^ any1b,
            Orf(Andf(Notf(var any1b), var any1a), Andf(Notf(var any2a) ,var any2b)) when any1a == any2a && any1b == any2b && IsLogic(any1a, any1b) => any1a ^ any1b,

            Impliesf(Notf(var any1), Notf(var any2)) when IsLogic(any1, any2) => any2.Implies(any1),

            _ => x
        };
    }
}
