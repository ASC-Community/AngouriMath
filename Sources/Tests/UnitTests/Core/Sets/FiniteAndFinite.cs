//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Core.Sets
{
    [Trait("Area", "Core")]
    public sealed class FiniteAndFinite
    {
        private readonly Set A = new FiniteSet(1,   3, 5);
        private readonly Set B = new FiniteSet(1,      5);
        private readonly Set C = new FiniteSet(  2, 3);

        private void Test(Entity actual, params Entity[] exp)
        {
            var finite = Assert.IsType<FiniteSet>(actual.InnerSimplified);
            Assert.Equal(new FiniteSet(exp), finite);
        }

        [Fact] public void Union1() => Test(A.Unite(B), 1, 3, 5);
        [Fact] public void Union2() => Test(B.Unite(A), 1, 3, 5);
        [Fact] public void Union3() => Test(A.Unite(C), 1, 2, 3, 5);
        [Fact] public void Union4() => Test(C.Unite(A), 1, 2, 3, 5);
        [Fact] public void Union5() => Test(B.Unite(C), 1, 2, 3, 5);
        [Fact] public void Union6() => Test(C.Unite(B), 1, 2, 3, 5);

        [Fact] public void Intersection1() => Test(A.Intersect(B), 1, 5);
        [Fact] public void Intersection2() => Test(B.Intersect(A), 1, 5);
        [Fact] public void Intersection3() => Test(A.Intersect(C), 3);
        [Fact] public void Intersection4() => Test(C.Intersect(A), 3);
        [Fact] public void Intersection5() => Test(B.Intersect(C));
        [Fact] public void Intersection6() => Test(C.Intersect(B));

        [Fact] public void Subtraction1() => Test(A.SetSubtract(B), 3);
        [Fact] public void Subtraction2() => Test(B.SetSubtract(A));
        [Fact] public void Subtraction3() => Test(A.SetSubtract(C), 1, 5);
        [Fact] public void Subtraction4() => Test(C.SetSubtract(A), 2);
        [Fact] public void Subtraction5() => Test(B.SetSubtract(C), 1, 5);
        [Fact] public void Subtraction6() => Test(C.SetSubtract(B), 2, 3);

        // A member with a variable may equal a member taken out, and is kept only under the
        // difference: { a, 1 } \ { 1 } is { a } for a != 1 and { } at a = 1. Each answer is
        // checked against the definition at values of a and b that meet the listed members.
        // https://github.com/asc-community/AngouriMath/issues/2770
        [Theory]
        [InlineData(@"{ a, 1 } \ { 1 }")]
        [InlineData(@"{ a, 1/2 } \ { 1/2 }")]
        [InlineData(@"{ a, -1 } \ { a }")]
        [InlineData(@"{ 22/7, b, 2 } \ { 2 }")]
        [InlineData(@"{ a, -sqrt(3), -1 } \ { a }")]
        [InlineData(@"{ a, b } \ { a }")]
        [InlineData(@"{ a, 1 } \ { 1, 2 }")]
        [InlineData(@"{ 1, 2 } \ { a }")]
        [InlineData(@"{ 1, 2, 3 } \ { 2, a }")]
        public void SubtractionKeepsAMemberThatMayEqualOneTakenOut2770(string input)
        {
            var difference = (SetMinusf)MathS.FromString(input);
            var simplified = difference.Simplify();
            var listed = new FiniteSet(((FiniteSet)difference.Left).Concat((FiniteSet)difference.Right));
            foreach (var a in new Entity[] { -1, 0, "1/2", 1, 2, "-sqrt(3)" })
                foreach (var b in new Entity[] { -1, 2 })
                {
                    var answer = Assert.IsType<FiniteSet>(simplified.Substitute("a", a).Substitute("b", b).Simplify());
                    foreach (var point in listed)
                    {
                        var at = point.Substitute("a", a).Substitute("b", b);
                        var left = (FiniteSet)difference.Left.Substitute("a", a).Substitute("b", b).Simplify();
                        var right = (FiniteSet)difference.Right.Substitute("a", a).Substitute("b", b).Simplify();
                        Assert.True(left.TryContains(at, out var inLeft) & right.TryContains(at, out var inRight));
                        Assert.True(answer.TryContains(at, out var inAnswer));
                        Assert.True(inAnswer == (inLeft && !inRight), $"{input} answered {simplified}: {at} at a = {a}, b = {b}");
                    }
                }
        }

        // What is decided is still answered: the members shown to be taken out go, and only the
        // members of the subtrahend a kept member may equal are left in it.
        // https://github.com/asc-community/AngouriMath/issues/2770
        [Fact] public void SubtractionTakesOutWhatIsDecided2770()
        {
            Assert.Equal(MathS.FromString(@"{ a } \ { 1 }"), MathS.FromString(@"{ a, 1 } \ { 1 }").Simplify());
            Assert.Equal(MathS.FromString(@"{ 1, 3 } \ { a }"), MathS.FromString(@"{ 1, 2, 3 } \ { 2, a }").Simplify());
            Test(MathS.FromString(@"{ x, 2 } \ { x, 2 }"));
            Test(MathS.FromString(@"{ 1, 2, 3 } \ { 2 }"), 1, 3);
        }

        // A member set written another way is the same member, in a difference and when the set
        // is built. https://github.com/asc-community/AngouriMath/issues/2773
        [Fact] public void SubtractionTakesOutAMemberSetWrittenAnotherWay2773()
            => Test(MathS.FromString(@"{ { (1 + sqrt(2))^2 }, 1 } \ { { 3 + 2 sqrt(2) } }"), 1);

        [Fact] public void AMemberSetWrittenAnotherWayIsOneMember2773()
        {
            Assert.Single(Assert.IsType<FiniteSet>(MathS.FromString(@"{ { sqrt(8) }, { 2 sqrt(2) } }")));
            Assert.Equal(2, Assert.IsType<FiniteSet>(MathS.FromString(@"{ { sqrt(8) }, { 2 sqrt(3) } }")).Count);
            Assert.Equal(2, Assert.IsType<FiniteSet>(MathS.FromString(@"{ { a }, { 1 } }")).Count);
        }

        // An evaluated difference has decimals, which do not decide the member set either way,
        // and stays written where it kept the member. https://github.com/asc-community/AngouriMath/issues/2773
        [Fact] public void AnEvaluatedDifferenceOfMemberSetsDoesNotKeepTheMember2773()
        {
            var evaluated = MathS.FromString(@"{ { sqrt(8) }, 1 } \ { { 2 sqrt(2) } }").Evaled;
            Assert.False(evaluated is FiniteSet { Count: 2 }, evaluated.ToString());
        }
    }
}
