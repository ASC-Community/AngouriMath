//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using GenericTensor.Core;
using AngouriMath.Core.Exceptions;
using HonkSharp.Laziness;
using AngouriMath.Extensions;
using System.Collections;

namespace AngouriMath
{
    using GenTensor = GenTensor<Entity, Entity.Matrix.EntityTensorWrapperOperations>;
    partial record Entity
    {
        #region Tensor

        /// <summary>Basic matrix implementation: <a href="https://en.wikipedia.org/wiki/Matrix_(mathematics)"/></summary>
        public sealed partial record Matrix : Entity, IEnumerable<Entity>
        {
            /// <summary>
            /// The inner matrix of type <see cref="GenTensor"/>.
            /// </summary>
            public GenTensor InnerMatrix { internal get; init; }

            /// <summary>
            /// Creates a <see cref="Entity.Matrix"/> from an instance of <see cref="GenTensor"/>.
            /// Since only 2-dimensional matrices are supported, it will throw an exception if the number
            /// of dimensions is too high or too low.
            /// </summary>
            /// <param name="innerMatrix">
            /// The instance of a matrix. It will be copied inside. Make sure,
            /// that it has exactly two dimensions. If a vector needs to be
            /// created, make it a normal matrix with one column.
            /// </param>
            /// <exception cref="InvalidMatrixOperationException">
            /// Is thrown if the number of dimensions of the passed
            /// tensor is not 2.
            /// </exception>
            public Matrix(GenTensor innerMatrix) : this(innerMatrix, toCopy: true) { }

            private Matrix(GenTensor innerMatrix, bool toCopy)
            {
                if (innerMatrix.Shape.Length != 2)
                    throw new InvalidMatrixOperationException(
                        $"Only matrices and vectors are supported, and this tensor has {innerMatrix.Shape.Length} dimensions");
                if (toCopy)
                    InnerMatrix = innerMatrix.Copy(false);
                else
                    InnerMatrix = innerMatrix;
            }

            /// <summary>Reuse the cache by returning the same object if possible</summary>
            Matrix New(GenTensor innerMatrix) =>
                innerMatrix.Iterate().All(tup => ReferenceEquals(InnerMatrix.GetValueNoCheck(tup.Index), tup.Value))
                ? this
                : new Matrix(innerMatrix) { Codomain = Codomain };
            internal override Priority Priority => Priority.Leaf;
            internal Matrix Elementwise(Func<Entity, Entity> operation) =>
                New(GenTensor.CreateTensor(InnerMatrix.Shape, indices => operation(InnerMatrix.GetValueNoCheck(indices))));
            internal Matrix Elementwise(Matrix other, Func<Entity, Entity, Entity> operation) =>
                InnerMatrix.Shape != other.InnerMatrix.Shape
                ? throw new InvalidMatrixOperationException(
                    "An elementwise operation needs both arguments of the same shape, and these are "
                    + $"{InnerMatrix.Shape} and {other.InnerMatrix.Shape}")
                : New(GenTensor.CreateTensor(InnerMatrix.Shape, indices =>
                        operation(InnerMatrix.GetValueNoCheck(indices), other.InnerMatrix.GetValueNoCheck(indices))));
            /// <inheritdoc/>
            public override Entity Replace(Func<Entity, Entity> func) => Elementwise(element => element.Replace(func));
            /// <inheritdoc/>
            protected override Entity[] InitDirectChildren() => InnerMatrix.Iterate().Select(tup => tup.Value).ToArray();

            /// <summary>
            /// Arithmetic on <see cref="Entity"/> as the tensor library wants it, so that a
            /// matrix can hold expressions rather than numbers.
            /// </summary>
            /// <remarks>
            /// Every operation here normalises its result with <see cref="InnerSimplified"/>.
            /// Without it an entry would accumulate the whole history of the operations that
            /// built it — a determinant over a 4×4 of symbols is a sum of products of sums, and
            /// left unnormalised it grows past being readable or comparable.
            /// </remarks>
            public readonly struct EntityTensorWrapperOperations : IOperations<Entity>
            {
                /// <summary>Their sum, normalised.</summary>
                public Entity Add(Entity a, Entity b) => (a + b).InnerSimplified;

                /// <summary>Their difference, normalised.</summary>
                public Entity Subtract(Entity a, Entity b) => (a - b).InnerSimplified;

                /// <summary>Their product, normalised.</summary>
                public Entity Multiply(Entity a, Entity b) => (a * b).InnerSimplified;

                /// <summary>Its negation, normalised.</summary>
                public Entity Negate(Entity a) => (-a).InnerSimplified;

                /// <summary>Their quotient, normalised.</summary>
                public Entity Divide(Entity a, Entity b) => (a / b).InnerSimplified;

                /// <summary>The multiplicative identity, which is the integer one.</summary>
                public Entity CreateOne() => Number.Integer.One;

                /// <summary>The additive identity, which is the integer zero.</summary>
                public Entity CreateZero() => Number.Integer.Zero;

                /// <summary>
                /// The entity itself. An <see cref="Entity"/> is immutable, so there is nothing
                /// to copy and sharing it is safe.
                /// </summary>
                public Entity Copy(Entity a) => a;

#pragma warning disable CA1822 // Mark members as static
                /// <summary>The entity itself, as the interface requires it be passed through.</summary>
                public Entity Forward(Entity a) => a;
#pragma warning restore CA1822 // Mark members as static

                /// <summary>
                /// Whether the two are the same expression. This is structural equality and not
                /// mathematical: <c>x + x</c> and <c>2 * x</c> are not equal here.
                /// </summary>
                public bool AreEqual(Entity a, Entity b) => a == b;

                /// <summary>
                /// Whether the entity is the literal zero — again structurally, so an expression
                /// that happens to be zero everywhere is not recognised as one.
                /// </summary>
                public bool IsZero(Entity a) => a == 0;

                /// <summary>The entity written out, as <see cref="Stringize()"/> writes it.</summary>
                public string ToString(Entity a) => a.Stringize();

                /// <summary>
                /// Not supported: an expression has no byte form here.
                /// </summary>
                /// <exception cref="NotSufficientlySupportedException">Always.</exception>
                public byte[] Serialize(Entity a)
                {
                    throw new NotSufficientlySupportedException(
                        $"Serializing `{a.Stringize()}` is not supported: an expression has no byte form here");
                }

                /// <summary>
                /// Not supported: an expression has no byte form here.
                /// </summary>
                /// <exception cref="NotSufficientlySupportedException">Always.</exception>
                public Entity Deserialize(byte[] data)
                {
                    throw new NotSufficientlySupportedException("Deserializing a matrix is not supported");
                }
            }
            /// <summary>
            /// The number of columns of a matrix. It is 1 for vectors.
            /// </summary>
            public int ColumnCount => InnerMatrix.Shape[1];

            /// <summary>
            /// The number of rows for matrices. The number of elements for vectors.
            /// </summary>
            public int RowCount => InnerMatrix.Shape[0];

            /// <summary>
            /// List of dimensions
            /// If you need matrix, list 2 dimensions 
            /// If you need vector, list 1 dimension (length of the vector)
            /// You can't list 0 dimensions
            /// </summary>
            public Matrix(Func<int[], Entity> operation, params int[] dims) : this(GenTensor.CreateTensor(new(dims), operation)) { }

            /// <summary>
            /// Returns the i-th element of a vector, or the i-th row of a matrix.
            /// </summary>
            public Entity this[int i] =>
                (IsVector, IsRowVector) switch
                {
                    (true, false) => InnerMatrix[i, 0],
                    (true, true) => AsScalar(),
                    _ => Enumerable
                                .Range(0, ColumnCount)
                                .Select(id => InnerMatrix[i, id])
                                .ToVector().T
                };

            private static Matrix ToMatrix(Entity entity)
                => entity is Matrix m ? m : MathS.Scalar(entity);

            /// <summary>
            /// <paramref name="simplified"/>, a simplification of a matrix of <paramref name="source"/>'s shape, as a matrix. A
            /// 1x1 matrix simplifies to its entry, and a cast threw InvalidCastException for the row echelon forms, and so for
            /// the rank, of every 1x1 matrix. A larger one simplifies to something that is not a matrix only where an entry has
            /// no value, which is a fault and still raises: wrapping it as a 1x1 matrix would give it a rank of 1.
            /// https://github.com/asc-community/AngouriMath/issues/2269,
            /// https://github.com/asc-community/AngouriMath/issues/2270
            /// </summary>
            internal static Matrix OfTheShapeOf(Matrix source, Entity simplified)
                => simplified is Matrix m ? m
                : source.RowCount == 1 && source.ColumnCount == 1 ? MathS.Scalar(simplified)
                : (Matrix)simplified;

            /// <summary>
            /// Access the tensor if it is a matrix
            /// </summary>
            public Entity this[int x, int y] => InnerMatrix[x, y];

            /// <summary>
            /// The submatrix spanned by the given rows and columns, for example
            /// <code>a[1.., ..]</code> for every row of a matrix but the first, or
            /// <code>a[..2, 1..3]</code> for the first two rows of its second and third columns.
            /// </summary>
            /// <remarks>
            /// Both extents have to be written out. A matrix indexed by one number gives a row
            /// while a vector indexed by one number gives an element, so a single range would
            /// have to mean one thing here and the other there --
            /// https://github.com/asc-community/AngouriMath/issues/443.
            /// </remarks>
            /// <exception cref="ArgumentOutOfRangeException">
            /// Thrown if either range reaches past the matrix.
            /// </exception>
            /// <exception cref="InvalidMatrixOperationException">
            /// Thrown if either range is empty, since a matrix has at least one row and one
            /// column.
            /// </exception>
            public Matrix this[Range rows, Range columns]
            {
                get
                {
                    var (firstRow, rowCount) = rows.GetOffsetAndLength(RowCount);
                    var (firstColumn, columnCount) = columns.GetOffsetAndLength(ColumnCount);
                    if (rowCount is 0 || columnCount is 0)
                        throw new InvalidMatrixOperationException(
                            $"A {rowCount}x{columnCount} matrix cannot be created; both extents must be non-empty");
                    return new Matrix(
                        indices => InnerMatrix[firstRow + indices[0], firstColumn + indices[1]],
                        rowCount, columnCount);
                }
            }

            /// <summary>
            /// Checks whether the matrix only contains one
            /// column.
            /// </summary>
            public bool IsVector => InnerMatrix.Shape[1] == 1;

            /// <summary>
            /// Checks whether it is a row vector, that is,
            /// the matrix has only one row
            /// </summary>
            public bool IsRowVector => InnerMatrix.Shape[0] == 1;

            /// <summary>
            /// Checks whether the matrix is square (has as many rows as columns)
            /// </summary>
            public bool IsSquare => InnerMatrix.Shape[0] == InnerMatrix.Shape[1];

            /// <summary>
            /// Determines whether a matrix is a scalar, that is, a one-by-one matrix
            /// </summary>
            public bool IsScalar => RowCount == 1 && ColumnCount == 1;

            /// <summary>
            /// Casts the matrix to a scalar. It is only
            /// possible if the matrix is 1x1 size.
            /// </summary>
            /// <exception cref="InvalidMatrixOperationException">
            /// Thrown if the matrix has size different from 1x1.
            /// </exception>
            public Entity AsScalar()
                => IsScalar
                    ? this[0, 0]
                    : throw new InvalidMatrixOperationException(
                        $"A 1x1 matrix expected, and `{Stringize()}` is {RowCount}x{ColumnCount}");

            /// <summary>Changes the order of axes in matrix</summary>
            public Matrix T => t.GetValue(static @this =>
                {
                    var newInner = @this.InnerMatrix.Copy(true);
                    newInner.TransposeMatrix();
                    return new(newInner);
                },
            this);
            private LazyPropertyA<Matrix> t;

            // Two algorithms, and which one runs is decided by the entries rather than by the
            // size. Bareiss' fraction-free elimination is O(n^3) and Laplace expansion is
            // O(n!), so Bareiss is tried first -- but it needs entries it can read as
            // polynomials over the rationals, and it says so by declining rather than by
            // guessing. https://github.com/asc-community/AngouriMath/issues/999
            //
            // *Ordinary* Gaussian elimination is not merely no cheaper than Laplace, it is
            // wrong here: it leaves the pivots as literal divisions, so the expression it
            // returns is undefined wherever a pivot vanishes -- at points where the
            // determinant itself is perfectly well defined. The determinant of a matrix over a
            // commutative ring is a polynomial in its entries, and neither Laplace nor Bareiss
            // ever leaves a quotient, so there is nothing to exclude either way.
            // https://github.com/asc-community/AngouriMath/issues/992
            /// <summary>
            /// The determinant, by fraction-free elimination where the entries are polynomials
            /// over the rationals and by Laplace expansion otherwise.
            /// </summary>
            /// <remarks>
            /// Both are exact and neither divides in a way that could exclude a point, so the
            /// two agree wherever both apply; which one ran is a fact about cost, not about the
            /// answer. Laplace is optimal for a fully symbolic matrix, whose determinant
            /// genuinely has n! terms.
            /// </remarks>
            public Entity? Determinant => determinant.GetValue(
                static @this =>
                {
                    if (!@this.IsSquare)
                        return null;
                    if (Functions.PolynomialDeterminant.Of(@this.RowCount, (r, c) => @this[r, c])
                        is { } byElimination)
                        return byElimination.InnerSimplified;
                    return Laplace(@this, 0, Enumerable.Range(0, @this.ColumnCount).ToArray()).InnerSimplified;
                },
                this
                );
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Entity?> determinant;

            /// <summary>
            /// The determinant of the rows from <paramref name="row"/> down and the given
            /// <paramref name="columns"/>, expanded along its first row.
            /// </summary>
            /// <remarks>
            /// Written over the entries rather than taken from GenericTensor, whose expansion
            /// compiles an expression tree, which a native build cannot publish -- <c>det(M)</c> in
            /// the parser makes this reachable from every one -- and writes its minors into a
            /// scratch matrix shared by every thread.
            /// https://github.com/asc-community/AngouriMath/issues/2147
            /// </remarks>
            private static Entity Laplace(Matrix matrix, int row, int[] columns)
            {
                if (columns.Length == 1)
                    return matrix[row, columns[0]];
                Entity? sum = null;
                for (var k = 0; k < columns.Length; k++)
                {
                    var rest = new int[columns.Length - 1];
                    for (int from = 0, to = 0; from < columns.Length; from++)
                        if (from != k)
                            rest[to++] = columns[from];
                    var term = matrix[row, columns[k]] * Laplace(matrix, row + 1, rest);
                    sum = sum is null ? term : k % 2 == 0 ? sum + term : sum - term;
                }
                return sum!;
            }

            /// <summary>
            /// The characteristic polynomial of this square matrix, <c>det(x I - A)</c> in the
            /// variable <paramref name="x"/>, written as a polynomial in it with each coefficient
            /// simplified: for <c>[[a, b], [c, d]]</c> it is <c>x^2 - (a + d) x + a d - b c</c>.
            /// <see langword="null"/> where the matrix is not square, or where <paramref name="x"/>
            /// already occurs in it, since then the polynomial would not be one in <paramref name="x"/>.
            /// </summary>
            /// <remarks>
            /// <para>
            /// The monic one: its leading coefficient is <c>1</c>, the next is minus the trace and
            /// the constant term is <c>(-1)^n det(A)</c>. <c>det(A - x I)</c>, the other convention,
            /// is <c>(-1)^n</c> times it; the monic one is the one the Cayley–Hamilton theorem and
            /// the minimal polynomial are stated with.
            /// </para>
            /// <para>
            /// It is the <see cref="Determinant"/> of <c>x I - A</c>, which divides by nothing: its
            /// entries are polynomials in <c>x</c> and the entries of <c>A</c>, and Bareiss'
            /// elimination and Laplace expansion both leave a polynomial. Gaussian elimination would
            /// leave its pivots, which are polynomials in <c>x</c>, as divisions, and the
            /// characteristic polynomial -- defined everywhere -- would have no value where one of
            /// them vanished. <a href="https://github.com/asc-community/AngouriMath/issues/381">#381</a>
            /// </para>
            /// </remarks>
            /// <example>
            /// <code>
            /// Console.WriteLine(MathS.Matrix(new Entity[,] { { 1, 2 }, { 3, 4 } }).CharacteristicPolynomial("x"));
            /// </code>
            /// Prints
            /// <code>
            /// x ^ 2 - 5 * x - 2
            /// </code>
            /// </example>
            public Entity? CharacteristicPolynomial(Variable x)
            {
                if (!IsSquare || ContainsNode(x))
                    return null;
                var shifted = MathS.Matrix(RowCount, ColumnCount, (row, column) => (row == column ? (Entity)x : 0) - this[row, column]);
                if (shifted.Determinant is not { } shiftedDeterminant)
                    return null;
                // Read off power by power, so that each coefficient is simplified on its own
                // rather than the whole left as the determinant's expansion wrote it.
                var byPower = Functions.Algebra.AnalyticalSolving.PolynomialSolver
                    .GatherMonomialInformation<PeterO.Numbers.EInteger, Functions.TreeAnalyzer.PrimitiveInteger>(
                        Sumf.LinearChildren(shiftedDeterminant.Expand()), x);
                if (byPower is null)
                    return shiftedDeterminant;
                Entity? polynomial = null;
                foreach (var power in byPower.Keys.OrderByDescending(static power => power))
                {
                    var coefficient = byPower[power].Simplify();
                    if (coefficient == 0)
                        continue;
                    Entity monomial = power.IsZero ? 1 : power.Equals(PeterO.Numbers.EInteger.One) ? x : MathS.Pow(x, Number.Integer.Create(power));
                    // A term whose coefficient reads more simply negated is subtracted, as it is
                    // written by hand: x^2 - 5 x, and x^2 - (a + d) x rather than + (-a - d) x.
                    var negated = (-coefficient).Simplify();
                    var subtracted = polynomial is not null
                        && (coefficient is Number.Real { EDecimal.IsNegative: true } || negated.Complexity < coefficient.Complexity);
                    var magnitude = subtracted ? negated : coefficient;
                    var term = magnitude == 1 ? monomial : power.IsZero ? magnitude : magnitude * monomial;
                    polynomial = polynomial is null ? term : subtracted ? polynomial - term : polynomial + term;
                }
                return polynomial ?? 0;
            }

            /// <summary>
            /// The eigenvalues of this square matrix: the roots of its
            /// <see cref="CharacteristicPolynomial"/>, as a set, a repeated root once.
            /// <see langword="null"/> where the matrix is not square.
            /// </summary>
            /// <remarks>
            /// The characteristic polynomial divides by nothing, so its roots carry no condition an
            /// elimination's pivots would bring: <c>[[0, J], [J, 0]]</c> has <c>J</c> and <c>-J</c>,
            /// which hold at <c>J = 0</c> too. Up to the fourth degree the roots are
            /// in radicals, and past it where the polynomial factors; otherwise the set is the one the
            /// equation solver leaves.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/1676">#1676</a>
            /// </remarks>
            /// <example>
            /// <code>
            /// Console.WriteLine(MathS.Matrix(new Entity[,] { { 2, 0, 0 }, { 0, 3, 4 }, { 0, 4, 9 } }).Eigenvalues);
            /// </code>
            /// Prints
            /// <code>
            /// { 1, 2, 11 }
            /// </code>
            /// </example>
            public Set? Eigenvalues => eigenvalues.GetValue(static @this =>
            {
                var lambda = Variable.CreateUnique(@this, "lambda");
                return @this.CharacteristicPolynomial(lambda) is { } polynomial ? AngouriMath.Functions.Algebra.EquationSolver.SolveBound(polynomial, lambda) : null;
            }, this);
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Set?> eigenvalues;

            /// <summary>Returns an inverse matrix if it exists</summary>
            /// <remarks>
            /// The <see cref="Adjugate"/> over the <see cref="Determinant"/>, entry by entry. GenericTensor's inversion
            /// took the determinant by elimination, which divides by the first pivot and multiplies it back: the
            /// determinant of <c>[[a, b], [c, d]]</c> came to <c>a * (d * a + -c * b) / a</c>, and simplifying its
            /// <c>a / a</c> wrote <c>provided not a = 0</c> on every entry of the inverse, which exists wherever the
            /// determinant is not 0, <c>a = 0</c> included; the rotation's inverse carried <c>cos t ≠ 0</c>. The
            /// determinant here is a polynomial in the entries and the adjugate's are cofactors, so neither divides.
            /// https://github.com/asc-community/AngouriMath/issues/2346
            /// </remarks>
            public Matrix? Inverse => inverse.GetValue(static @this =>
            {
                if (!@this.IsSquare)
                    return null;
                if (@this.Determinant is not { } determinant || IsZeroAsAValue(determinant))
                    return null;
                if (@this.Adjugate is not { } adjugate)
                    return null;
                return OfTheShapeOf(@this, MathS.Matrix(@this.RowCount, @this.ColumnCount,
                    (row, column) => adjugate[row, column] / determinant).InnerSimplified);
            }, this);
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Matrix?> inverse;


            /// <summary>
            /// The Add operator. Performs an active operation
            /// (elementwise addition of two matrices or vectors)
            /// and then applies inner simplification
            /// </summary>
            public static Matrix operator +(Matrix m1, Matrix m2)
            {
                if (m1.InnerMatrix.Shape != m2.InnerMatrix.Shape)
                    throw new InvalidMatrixOperationException(
                        $"Cannot add matrices or vectors of shapes {m1.InnerMatrix.Shape} and {m2.InnerMatrix.Shape}");
                // GenericTensor caches the compiled elementwise loop in an unsynchronised
                // dictionary, so the entry has to be there before several threads read it.
                // See Functions.GenTensorGuard.
                Functions.GenTensorGuard.EnsurePiecewiseCacheWarmed();
                return ToMatrix(new Matrix(GenTensor.PiecewiseAdd(m1.InnerMatrix, m2.InnerMatrix)).InnerSimplified);
            }

            /// <summary>
            /// The Subtract operator. Performs an active operation
            /// (elementwise subtraction of two matrices or vectors)
            /// and then applies inner simplification
            /// </summary>
            public static Matrix operator -(Matrix m1, Matrix m2)
            {
                if (m1.InnerMatrix.Shape != m2.InnerMatrix.Shape)
                    throw new InvalidMatrixOperationException(
                        $"Cannot subtract matrices or vectors of shapes {m1.InnerMatrix.Shape} and {m2.InnerMatrix.Shape}");
                // See Functions.GenTensorGuard, as for the addition above.
                Functions.GenTensorGuard.EnsurePiecewiseCacheWarmed();
                return ToMatrix(new Matrix(GenTensor.PiecewiseSubtract(m1.InnerMatrix, m2.InnerMatrix)).InnerSimplified);
            }

            /// <summary>
            /// The Multiply operator. Performs an active operation
            /// (matrix multiplication of two matrices)
            /// and then applies inner simplification
            /// </summary>
            public static Matrix operator *(Matrix m1, Matrix m2)
            {
                if (m1.ColumnCount != m2.RowCount)
                    throw new InvalidMatrixOperationException(
                        $"Cannot multiply matrices of shapes {m1.InnerMatrix.Shape} and {m2.InnerMatrix.Shape}");
                return ToMatrix(new Matrix(GenTensor.MatrixMultiply(m1.InnerMatrix, m2.InnerMatrix)).InnerSimplified);
            }

            /// <summary>
            /// Performs a binary power of the matrix.
            /// The matrix must be a square matrix.
            /// </summary>
            /// <returns>
            /// A matrix to the given power with InnerSimplified
            /// applied.
            /// </returns>
            /// <remarks>
            /// A negative power of a matrix with an entry that is not a number is a positive power of the adjugate
            /// over the determinant, as <see cref="Inverse"/> has been since https://github.com/asc-community/AngouriMath/issues/2346.
            /// GenericTensor's inverse took the determinant by elimination, divided by its first pivot, so
            /// <c>[[a, b], [c, d]]^(-1)</c> had entries <c>d / (a * (d * a - c * b) / a)</c>, which simplified to a
            /// condition that <c>a</c> is not 0: at <c>a = 0</c> it had no value, where <c>[[0, 1], [1, 0]]</c> is
            /// its own inverse. https://github.com/asc-community/AngouriMath/issues/2564
            /// </remarks>
            /// <exception cref="InvalidMatrixOperationException">
            /// The matrix is not square, or the power is negative and the matrix has no inverse.
            /// </exception>
            public Matrix Pow(int exp)
            {
                if (!IsSquare)
                    throw new InvalidMatrixOperationException(
                        $"Cannot raise a non-square matrix to a power, and this one is {RowCount}x{ColumnCount}");
                if (exp >= 0 || IsAMatrixOfNumbers(this))
                {
                    // A matrix of numbers has no pivot that may be 0, and GenericTensor's inverse of one is exact.
                    if (exp < 0 && Determinant is { } numericDeterminant && numericDeterminant == 0)
                        throw new InvalidMatrixOperationException("A matrix whose determinant is 0 has no inverse, and so no negative power");
                    return new(InnerMatrix.MatrixPower(exp));
                }
                // Not through Inverse, which can take GenericTensor's adjugate: that compiles an expression tree,
                // which a native build cannot publish, and every node reaches this.
                if (Determinant is not { } determinant || IsZeroAsAValue(determinant))
                    throw new InvalidMatrixOperationException("A matrix whose determinant is 0 has no inverse, and so no negative power");
                var adjugate = CofactorAdjugate(this);
                var inverse = OfTheShapeOf(this, MathS.Matrix(RowCount, ColumnCount,
                    (row, column) => adjugate[row, column] / determinant).InnerSimplified);
                // -(exp + 1) + 1 rather than -exp, which int.MinValue does not have.
                return exp == -1 ? inverse : inverse.Pow(-(exp + 1)) * inverse;
            }

            /// <summary>
            /// Returns the n-th power of the
            /// given vector or matrix. It is
            /// the same as sequential applying 
            /// n-1 <see cref="TensorProduct"/> to this.
            /// </summary>
            /// <param name="exp">
            /// The power, or the number
            /// of operands in the a *** a *** ... *** a expression
            /// </param>
            /// <returns>
            /// Non-simplified tensor
            /// powered vector or matrix. If it
            /// initially had size n x m, it will have
            /// the size of 2^n x 2^m.
            /// </returns>
            public Matrix TensorPower(int exp)
                => exp switch
                {
                    <= 0 => throw new InvalidMatrixOperationException(
                        $"A tensor power argument must be positive, and {exp} was given"),
                    1 => this,
                    _ when exp % 2 is 0 => TensorProduct(this, this).TensorPower(exp / 2),
                    _ => TensorProduct(TensorProduct(this, this).TensorPower(exp / 2), this)
                };

            /// <summary>
            /// Creates a square identity matrix
            /// </summary>
            public static Matrix I(int size)
                => new(GenTensor.CreateIdentityMatrix((int)size));

            /// <summary>
            /// Creates a rectangular identity matrix
            /// with the given size
            /// </summary>
            public static Matrix I(int rowCount, int colCount)
            {
                var inn = GenTensor.CreateMatrix(rowCount, colCount);
                for (int x = 0; x < rowCount; x++)
                    for (int y = 0; y < colCount; y++)
                        inn[x, y] = x == y ? 1 : 0;
                return new(inn);
            }

            /// <summary>
            /// Gets the enumerator. It is required by the interface
            /// IEnumerable, which lets us enumerate over the matrix or vector
            /// </summary>
            /// <returns></returns>
            public IEnumerator<Entity> GetEnumerator()
            {
                for (int i = 0; i < RowCount; i++)
                    yield return this[i];
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            /// <summary>
            /// Matrix's form, transformed via Gaussian elimination.
            /// </summary>
            /// <remarks>
            /// Both forms divide as they go, each entry an exact quotient: GenericTensor's SafeDivision variants kept
            /// every entry as a numerator and a denominator never reduced against each other, the pairs grew with every
            /// row operation, and the 4x4 of https://github.com/asc-community/AngouriMath/issues/2270 ended with a
            /// denominator near 1e-246, which https://github.com/asc-community/AngouriMath/issues/2277 made a NaN. A
            /// pivot is the first entry of its column, from the current row down, that is not zero, and a symbolic
            /// entry is simplified to say so; see <see cref="Eliminate"/>.
            /// </remarks>
            public Matrix RowEchelonForm =>
                @ref.GetValue(static @this =>
                    OfTheShapeOf(@this, MathS.Matrix(Eliminate(@this, reduced: false).Entries).InnerSimplified),
                    this);
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Matrix> @ref;

            /// <summary>
            /// Reduced row echelon form via Gaussian elimination.
            /// </summary>
            /// <remarks>
            /// Each pivot row is divided by its pivot, so that where a pivot is symbolic the form holds where that
            /// pivot is not 0, and the quotients say so as their simplification does.
            /// </remarks>
            public Matrix ReducedRowEchelonForm =>
                rref.GetValue(static @this =>
                    OfTheShapeOf(@this, MathS.Matrix(Eliminate(@this, reduced: true).Entries).InnerSimplified),
                    this);
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Matrix> rref;

            /// <summary>
            /// The number of linearly independent rows: of the elimination's pivots. For a symbolic matrix it is the
            /// rank for general values of the symbols, as over the field of rational functions in them: the rank of
            /// <c>[[a, b], [2 a, 2 b]]</c> is 1, which is 0 where <c>a = b = 0</c>.
            /// </summary>
            public int Rank =>
                rank.GetValue(static @this => Eliminate(@this, reduced: false).Pivots, this);
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<int> rank;

            /// <summary>
            /// Gaussian elimination over the entries, to the row echelon form, or with <paramref name="reduced"/> to the
            /// reduced one, and the number of pivots it found.
            /// </summary>
            /// <remarks>
            /// GenericTensor's elimination asked whether a pivot was the literal 0, and an entry the elimination had
            /// itself made, like <c>c + -c / a * a</c>, is 0 without being written so: it was chosen and divided by, and
            /// the reduced form of <c>[[a, b], [c, d]]</c> simplified to NaN and the rank of <c>[[a, b], [2 a, 2 b]]</c>
            /// was 2. Each entry the elimination makes is normalised, a rational function over the rationals to its
            /// canonical quotient (<see cref="Functions.RationalFunction"/>), where being 0 is being the literal 0, and
            /// the third row of <c>[[a, b, c], [d, e, f], [a + d, b + e, c + f]]</c> is 0 as it should be; anything
            /// else is simplified when it is asked whether it is 0.
            /// https://github.com/asc-community/AngouriMath/issues/2345
            /// </remarks>
            private static (Entity[,] Entries, int Pivots) Eliminate(Matrix matrix, bool reduced)
            {
                var (rows, columns) = (matrix.RowCount, matrix.ColumnCount);
                var entries = new Entity[rows, columns];
                for (var r = 0; r < rows; r++)
                    for (var c = 0; c < columns; c++)
                        entries[r, c] = matrix[r, c];
                var row = 0;
                for (var column = 0; column < columns && row < rows; column++)
                {
                    var pivotRow = -1;
                    for (var r = row; r < rows && pivotRow < 0; r++)
                        if (IsZeroEntry(entries[r, column]))
                            entries[r, column] = Number.Integer.Zero;
                        else
                            pivotRow = r;
                    if (pivotRow < 0)
                        continue;
                    if (pivotRow != row)
                        for (var c = 0; c < columns; c++)
                            (entries[row, c], entries[pivotRow, c]) = (entries[pivotRow, c], entries[row, c]);
                    var pivot = entries[row, column];
                    if (reduced)
                    {
                        for (var c = column + 1; c < columns; c++)
                            entries[row, c] = Normalised(entries[row, c] / pivot);
                        entries[row, column] = pivot = Number.Integer.One;
                    }
                    for (var r = reduced ? 0 : row + 1; r < rows; r++)
                    {
                        if (r == row || entries[r, column] is Number.Complex { IsZero: true })
                            continue;
                        var factor = Normalised(entries[r, column] / pivot);
                        for (var c = column + 1; c < columns; c++)
                            entries[r, c] = Normalised(entries[r, c] - factor * entries[row, c]);
                        entries[r, column] = Number.Integer.Zero;
                    }
                    row++;
                }
                return (entries, row);
            }

            /// <summary>
            /// An entry the elimination made, normalised: a number as it is, a rational function over the rationals as
            /// its canonical quotient, which keeps the entries from growing with each row operation, and anything else
            /// as its inner simplification; in each case without a condition on where it has a value.
            /// </summary>
            /// <remarks>
            /// The elimination is over the field of rational functions in the symbols, where a pivot is not 0 and
            /// dividing by it is exact. The canonical quotient keeps the points where an expression has no value, so
            /// the factor <c>-2 b / b</c> is <c>-2 provided not b = 0</c>, and the row operation made from it was an
            /// entry no step could read: neither the canonical quotient, which takes no condition, nor
            /// <c>Simplify</c>, which left <c>-2 d + 2 - (-2) (d - 1) provided not b = 0</c> as it was. It was taken
            /// for a pivot, the rank of <c>[[b, d - 1], [-2 b, -2 d + 2]]</c> was 2, and the reduced form of
            /// <c>[[x, c, x], [x, b, d], [-3 x, -c - 2 b, -2 d - x]]</c> was the identity. The condition is that a
            /// pivot is not 0, which is what the forms and the rank already say they assume.
            /// https://github.com/asc-community/AngouriMath/issues/2757
            /// </remarks>
            private static Entity Normalised(Entity entry)
            {
                var inner = Unconditioned(entry.InnerSimplified);
                if (inner is Number)
                    return inner;
                return Functions.RationalFunction.TryCanonicalize(inner, out var canonical, wholeCoefficients: true)
                    ? Unconditioned(canonical)
                    : inner;
            }

            /// <summary><paramref name="entry"/> without the conditions on where it has a value.</summary>
            private static Entity Unconditioned(Entity entry)
            {
                while (entry is Providedf(var expression, _))
                    entry = expression;
                return entry;
            }

            /// <summary>
            /// Whether an entry is 0: a number exactly, a rational function over the rationals by its canonical quotient,
            /// anything else by its values at sampled points where they decide it, and otherwise once simplified, a
            /// condition on the zero set aside, since an entry that is 0 wherever it has a value is no pivot to divide by.
            /// </summary>
            /// <remarks>
            /// The canonical quotient declines past its bound on size, and the entries of a 4x4 elimination pass it:
            /// <c>Simplify</c> did not find the 0 in a quotient of a thousand nodes, and the rank of a singular 4x4 of
            /// polynomials was 4. https://github.com/asc-community/AngouriMath/issues/2757
            /// </remarks>
            private static bool IsZeroEntry(Entity entry)
            {
                entry = Unconditioned(entry);
                if (entry is Number.Complex number)
                    return number.IsZero;
                // The canonical 0 of a quotient is 0 provided its denominator is not: b / a - b / a.
                if (Functions.RationalFunction.TryCanonicalize(entry, out var canonical))
                    return Unconditioned(canonical) is Number.Complex { IsZero: true };
                if (IsZeroAtSampledPoints(entry) is { } byValue)
                    return byValue;
                if (IsZeroWithEachFunctionASymbol(entry))
                    return true;
                return Unconditioned(entry.Simplify()) is Number.Complex { IsZero: true };
            }

            /// <summary>
            /// Whether <paramref name="entry"/> is 0 whatever the values of the functions in it, each taken for a symbol of
            /// its own, equal ones for one: <c>y (a + floor(x)) - y floor(x) - a y</c> is. That is a 0 whether or not
            /// anything evaluates the functions, and it says nothing of an entry that is 0 by what one of them is.
            /// https://github.com/asc-community/AngouriMath/issues/3128
            /// </summary>
            private static bool IsZeroWithEachFunctionASymbol(Entity entry)
            {
                var symbols = new Dictionary<Entity, Variable>();
                var written = WithSymbols(entry);
                if (symbols.Count == 0)
                    return false;
                return Functions.RationalFunction.TryCanonicalize(written, out var canonical)
                    ? Unconditioned(canonical) is Number.Complex { IsZero: true }
                    : IsZeroAtSampledPoints(written) is true;

                Entity WithSymbols(Entity expr)
                {
                    switch (expr)
                    {
                        case Variable or Number:
                            return expr;
                        case Sumf(var left, var right):
                            return WithSymbols(left) + WithSymbols(right);
                        case Minusf(var left, var right):
                            return WithSymbols(left) - WithSymbols(right);
                        case Mulf(var left, var right):
                            return WithSymbols(left) * WithSymbols(right);
                        case Divf(var left, var right):
                            return WithSymbols(left) / WithSymbols(right);
                        case Powf(var @base, Number.Integer power):
                            return MathS.Pow(WithSymbols(@base), power);
                    }
                    if (!symbols.TryGetValue(expr, out var symbol))
                        symbols[expr] = symbol = Variable.CreateUnique(entry, $"f{symbols.Count}");
                    return symbol;
                }
            }

            /// <summary>
            /// Whether <paramref name="entry"/> is 0 at seven sets of values for its symbols, distinct and off any short
            /// decimal, two of them positive, three with the signs of <see cref="NegatedInSet"/> and two off the real line:
            /// <see langword="false"/> where an enclosure of its value at one of them excludes 0,
            /// <see langword="true"/> where at two or more it is within <c>1e-30</c> of 0 and at none away from it, and
            /// <see langword="null"/> where the evaluation cannot place it.
            /// </summary>
            /// <remarks>
            /// <para>
            /// The enclosures are rigorous, so a value away from 0 is a nonzero entry. A rational function that is not
            /// 0 vanishes on a set of measure zero, and points like these landing on it to thirty digits is not a thing
            /// that happens by accident; for the elimination's purposes, which is the rank for general values of the
            /// symbols, an entry 0 at all of them is 0.
            /// </para>
            /// <para>
            /// An entry that is not a rational function can be 0 on a whole region, and <c>a - abs(a)</c> is 0 for
            /// every positive <c>a</c> and <c>2 a</c> for every negative one. With only odd-indexed symbols negated the
            /// first symbol was never negative, it was read as 0, and the rank of <c>[[1, abs(a)], [1, a]]</c> was 1.
            /// So every symbol is sampled negative, and any two of opposite parity in all four combinations of sign.
            /// A set only adds a point at which an entry may be shown not to be 0, so it cannot take a pivot away.
            /// https://github.com/asc-community/AngouriMath/issues/2925
            /// </para>
            /// <para>
            /// A symbol stands for a complex number, and <c>x - Re(x)</c> and <c>x^2 - abs(x)^2</c> are 0 for every real
            /// one. So it is sampled off the real line too, unless <see cref="MathS.Settings.Codomain"/> is the reals.
            /// https://github.com/asc-community/AngouriMath/issues/3128
            /// </para>
            /// <para>
            /// All of those are between -3 and 3, and <c>1 + sgn(x - 5)</c> is 0 at every one of them and 2 above 5, as
            /// <c>sqrt((x + 5)^2) - (x + 5)</c> is 0 there and not below -5. So an entry 0 at them is asked at
            /// <see cref="PointsPastTheSampled"/> as well, which can only show that it is not 0.
            /// https://github.com/asc-community/AngouriMath/issues/3183
            /// </para>
            /// </remarks>
            private static bool? IsZeroAtSampledPoints(Entity entry)
            {
                var ofExactNumbers = IsOfExactNumbers(entry);
                // The evaluations read a real and an imaginary part and a logarithm, and neither of these.
                entry = entry.Replace(static node => node switch
                {
                    Conjugatef(var argument) => new Ref(argument) - MathS.i * new Imf(argument),
                    Argf(var argument) => new Imf(MathS.Ln(argument)),
                    _ => node
                });
                var symbols = entry.Vars.Distinct().ToList();
                var zeros = 0;
                var sets = MathS.Settings.Codomain.Value == Domain.Real ? SampledValues.Length : SampledValues.Length + 2;
                for (var set = 0; set < sets; set++)
                {
                    var pinned = entry;
                    for (var i = 0; i < symbols.Count; i++)
                    {
                        if (set < SampledValues.Length)
                            pinned = pinned.Substitute(symbols[i], Number.Real.Create(NegatedInSet(set, i) ? Sampled(set, i).Negate() : Sampled(set, i)));
                        // Off the real line, to the right of the imaginary axis and above the real one, then the opposite.
                        else
                            pinned = pinned.Substitute(symbols[i], set == SampledValues.Length
                                ? Number.Complex.Create(Sampled(0, i), Sampled(1, i))
                                : Number.Complex.Create(Sampled(2, i).Negate(), Sampled(3, i).Negate()));
                    }
                    switch (IsZeroAtAPoint(pinned, ofExactNumbers))
                    {
                        case false:
                            return false;
                        case true:
                            zeros++;
                            break;
                    }
                    if (symbols.Count == 0)
                        return zeros > 0 ? true : null;
                }
                if (zeros < 2)
                    return null;
                foreach (var point in PointsPastTheSampled(entry))
                {
                    var pinned = entry;
                    for (var i = 0; i < symbols.Count; i++)
                        pinned = pinned.Substitute(symbols[i], Number.Real.Create(point(i)));
                    if (IsZeroAtAPoint(pinned, ofExactNumbers) is false)
                        return false;
                }
                return true;
            }

            /// <summary>The value of the symbol at <paramref name="index"/> in <see cref="SampledValues"/>'s set <paramref name="set"/>.</summary>
            private static PeterO.Numbers.EDecimal Sampled(int set, int index)
                => PeterO.Numbers.EDecimal.FromString(SampledValues[set][index % SampledValues[set].Length])
                    .Add(PeterO.Numbers.EDecimal.FromInt32(index / SampledValues[set].Length));

            /// <summary>
            /// The real points at which an entry that is 0 near the origin may not be: far out on either side, past any
            /// place its constants put a linear argument's zero, and, for one with a function that jumps, on either side
            /// of each of its constants and of the opposite.
            /// </summary>
            private static IEnumerable<System.Func<int, PeterO.Numbers.EDecimal>> PointsPastTheSampled(Entity entry)
            {
                var constants = entry.Nodes.OfType<Number.Real>().Where(static number => number.IsFinite && !number.IsZero)
                    .Select(static number => number.EDecimal.Abs()).Distinct().ToList();
                var past = PeterO.Numbers.EDecimal.FromInt32(100);
                foreach (var constant in constants)
                    past = past.Multiply(constant.CompareTo(PeterO.Numbers.EDecimal.One) >= 0
                            ? constant.Add(PeterO.Numbers.EDecimal.One)
                            : PeterO.Numbers.EDecimal.One.Divide(constant, PeterO.Numbers.EContext.Decimal128).Add(PeterO.Numbers.EDecimal.One))
                        .RoundToPrecision(PeterO.Numbers.EContext.Decimal128);
                foreach (var scale in new[] { PeterO.Numbers.EDecimal.FromInt32(100), past })
                {
                    yield return index => Sampled(0, index).Multiply(scale);
                    yield return index => Sampled(4, index).Multiply(scale).Negate();
                }
                if (!entry.Nodes.Any(static node => node is Signumf or Iversonf or Piecewise or Floorf or Ceilf or Roundf or Modf))
                    yield break;
                foreach (var constant in constants.Take(MostConstantsSampledAround))
                    foreach (var sign in new[] { 1, -1 })
                        foreach (var side in new[] { 1, -1 })
                            yield return index => constant.Multiply(PeterO.Numbers.EDecimal.FromInt32(sign))
                                .Add(Sampled(0, index).Multiply(PeterO.Numbers.EDecimal.FromString("0.01")).Multiply(PeterO.Numbers.EDecimal.FromInt32(side)));
            }

            /// <summary>The most constants of an entry whose either side is sampled.</summary>
            private const int MostConstantsSampledAround = 8;

            [Core.ConstantField]
            private static readonly string[][] SampledValues =
            {
                new[] { "1.3719264803", "0.6182947351", "2.2360917423", "1.9137402968", "0.8329471056", "1.1307846219" },
                new[] { "0.7243918605", "1.5821036479", "1.0476293158", "2.6913584027", "1.2650719384", "0.9384152706" },
                new[] { "1.8462075193", "0.5397162804", "1.6928403517", "0.9215847360", "2.1473960582", "1.4087625391" },
                new[] { "1.2195738406", "2.4730581962", "0.6849217305", "1.7563029841", "0.9071846253", "2.0384759162" },
                new[] { "0.8936152470", "1.1748309265", "2.5917406138", "0.7402853619", "1.4629570384", "1.6271938045" },
            };

            /// <summary>
            /// Whether the symbol at <paramref name="index"/> takes the negative of its value in
            /// <see cref="SampledValues"/>'s set <paramref name="set"/>: the odd-indexed ones in the third set, the
            /// even-indexed ones in the fourth, and all of them in the fifth.
            /// </summary>
            private static bool NegatedInSet(int set, int index)
                => set switch
                {
                    2 => index % 2 == 1,
                    3 => index % 2 == 0,
                    4 => true,
                    _ => false,
                };

            /// <summary>
            /// Whether a number with no symbols is 0: <see langword="false"/> where an enclosure of it excludes 0,
            /// <see langword="true"/> where one at forty or eighty digits is within <c>1e-30</c> of it, otherwise
            /// <see langword="null"/>. Where the entry is <paramref name="ofExactNumbers"/>, one that near 0 is read in as
            /// many digits as it takes to tell it from 0: the rank of <c>[[1, erf(20)], [1, 1]]</c>, whose determinant is
            /// <c>5.4 10^(-176)</c>, was 1. One with a decimal in it is no nearer its value than the decimal is.
            /// https://github.com/asc-community/AngouriMath/issues/3129
            /// </summary>
            private static bool? IsZeroAtAPoint(Entity value, bool ofExactNumbers)
            {
                if (Numerics.IntervalEvaluation.Of(value) is { IsFinite: true } inDoubles
                    && (!inDoubles.Re.ContainsZero || !inDoubles.Im.ContainsZero))
                    return false;
                foreach (var digits in new[] { 40, 80 })
                    if (Numerics.PreciseEvaluation.Of(value, digits) is { IsFinite: true } inDecimals)
                    {
                        if (!inDecimals.Re.ContainsZero || !inDecimals.Im.ContainsZero)
                            return false;
                        if (PeterO.Numbers.EDecimal.Max(inDecimals.Re.Magnitude, inDecimals.Im.Magnitude)
                                .CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) <= 0)
                            return !ofExactNumbers || !IsShownNotToBe(WithErrorFunctionTailsWritten(value), Number.Integer.Zero);
                    }
                return null;
            }

            /// <summary>
            /// Adjugate form of a matrix: the transpose of its cofactors, each the signed <see cref="Determinant"/> of a
            /// minor. <see langword="null"/> for a matrix that is not square.
            /// </summary>
            /// <remarks>
            /// GenericTensor's adjugate took each minor by elimination, which divides by its first pivot and multiplies
            /// it back, so an entry of the adjugate of <c>[[a, 1, 0], [0, b, 1], [1, 0, c]]</c> was <c>a * c * a / a</c>,
            /// which simplified to a condition that <c>a</c> is not 0. The adjugate is a matrix of polynomials in the
            /// entries and has a value everywhere, and so does the inverse wherever the determinant is not 0.
            /// https://github.com/asc-community/AngouriMath/issues/2564
            /// </remarks>
            public Matrix? Adjugate =>
                adjugate.GetValue(static @this =>
                    {
                        if (!@this.IsSquare)
                            return null;
                        // A matrix of numbers has no pivot that may be 0, and its minors are taken as they were:
                        // decimals near 1e50 lose digits to a cofactor's products either way, and GenericTensor's
                        // order of operations is the one #561's inverse is pinned to.
                        // The adjugate takes every minor in one process-wide scratch matrix. See Functions.GenTensorGuard.
                        if (IsAMatrixOfNumbers(@this))
                            return ToMatrix(Functions.GenTensorGuard.Adjoint(@this.InnerMatrix));
                        return CofactorAdjugate(@this);
                    },
                    this);

            /// <summary>
            /// Whether this matrix is square and has no inverse: its <see cref="Determinant"/> is zero as a
            /// value, which <see cref="IsZeroAsAValue"/> decides.
            /// </summary>
            internal bool IsSingular => IsSquare && (Determinant is not { } determinant || IsZeroAsAValue(determinant));

            /// <summary>
            /// Whether <paramref name="determinant"/> is zero for every value of its symbols, and not only
            /// where it is written as <c>0</c>.
            /// </summary>
            /// <remarks>
            /// <para>
            /// Laplace expansion writes the determinant of a matrix whose entries are not polynomials, and
            /// writes it as it multiplied: <c>(e^x)^2 - e^(2x)</c> for <c>[[e^x, e^(2x)], [1, e^x]]</c>,
            /// <c>sin(2x) - 2 sin(x) cos(x)</c> for <c>[[sin(2x), 2 sin(x)], [cos(x), 1]]</c>. Both are zero
            /// and neither is <c>0</c>, and the inverse divided the adjugate by them: a matrix of <c>NaN</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2598
            /// </para>
            /// <para>
            /// A value away from zero at one point is not zero everywhere, which settles an invertible matrix
            /// without simplifying. Otherwise the determinant is zero only where <c>Simplify</c> proves it, so a
            /// determinant that merely passes near zero at the point is not taken for one. A
            /// <c>0 provided C</c> is zero wherever the entries have a value.
            /// </para>
            /// </remarks>
            private static bool IsZeroAsAValue(Entity determinant)
            {
                if (determinant == 0)
                    return true;
                var pinned = determinant;
                var values = new[] { 1.37, 0.61, 2.23, 1.91, 0.83, 1.13 };
                var index = 0;
                foreach (var symbol in determinant.Vars.Distinct().ToList())
                    pinned = pinned.Substitute(symbol, values[index++ % values.Length]);
                if (pinned.Evaled is Number.Complex { IsNaN: false } atAPoint
                    && ((Number.Real)atAPoint.Abs()).EDecimal.ToDouble() > 1e-9)
                    return false;
                return determinant.Simplify() is Number.Integer { IsZero: true } or Providedf(Number.Integer { IsZero: true }, _);
            }

            private static bool IsAMatrixOfNumbers(Matrix matrix)
                => Enumerable.Range(0, matrix.RowCount).All(row =>
                       Enumerable.Range(0, matrix.ColumnCount).All(column => matrix[row, column] is Number));

            /// <summary>
            /// The adjugate of a square matrix, each entry the signed exact <see cref="Determinant"/> of a minor:
            /// nothing is divided, and nothing goes through GenericTensor.
            /// </summary>
            private static Matrix CofactorAdjugate(Matrix matrix)
            {
                var n = matrix.RowCount;
                if (n == 1)
                    return OfTheShapeOf(matrix, MathS.Matrix(1, 1, (_, _) => Number.Integer.One));
                return OfTheShapeOf(matrix, MathS.Matrix(n, n, (row, column) =>
                {
                    // The cofactor of the entry in row `column` and column `row`, which is the transpose.
                    var minor = MathS.Matrix(n - 1, n - 1, (r, c) =>
                        matrix[r < column ? r : r + 1, c < row ? c : c + 1]);
                    var determinant = minor.Determinant!;
                    return (row + column) % 2 == 0 ? determinant : -determinant;
                }).InnerSimplified);
            }
            // Computed by arithmetic on the entries, which the settings round: https://github.com/asc-community/AngouriMath/issues/2479
            private Convenience.SettingsDependent<Matrix?> adjugate;

            /// <summary>
            /// Returns a vector, where the i-th element
            /// is the [i, i] element of the matrix. The number
            /// of elements in it equals the minimum of <see cref="RowCount"/> and <see cref="ColumnCount"/>
            /// </summary>
            public Matrix MainDiagonal =>
                mainDiagonal.GetValue(static @this =>
                    Enumerable.Range(0, Math.Min(@this.RowCount, @this.ColumnCount))
                        .Select(i => @this[i, i]).ToVector()
                , this);
            private LazyPropertyA<Matrix> mainDiagonal;

            /// <summary>
            /// The trace of a square matrix, the sum of the entries on its main diagonal, or
            /// <see langword="null"/> for any other matrix, as <see cref="Determinant"/> is.
            /// </summary>
            /// <remarks>
            /// It summed the diagonal of any matrix, so the trace of <c>[[1, 2, 3], [4, 5, 6]]</c> was
            /// <c>1 + 5</c>, where <c>trace(...)</c> refuses it: the trace is defined for a square
            /// matrix, as the sum of its eigenvalues.
            /// https://github.com/asc-community/AngouriMath/issues/2565
            /// </remarks>
            public Entity? Trace => trace.GetValue(static @this =>
                @this.IsSquare ? TreeAnalyzer.MultiHangBinary(@this.MainDiagonal.ToList(), (a, b) => a + b) : null,
                this);
            private LazyPropertyA<Entity?> trace;

            /// <summary>
            /// Creates a new vector with the specified element being
            /// set to a new value
            /// </summary>
            public Matrix WithElement(int index, Entity newElement)
            {
                if (!IsVector && !IsRowVector)
                    throw new InvalidMatrixOperationException(
                        $"A vector or a row vector is expected, and `{Stringize()}` is {RowCount}x{ColumnCount}");
                var newInner = InnerMatrix.Copy(false);
                if (IsVector)
                    newInner[index, 0] = newElement;
                else
                    newInner[0, index] = newElement;
                return new(newInner, toCopy: false);
            }

            /// <summary>
            /// Creates a new matrix with the specified element being
            /// set to a new value
            /// </summary>
            public Matrix WithElement(int x, int y, Entity newElement)
            {
                var newInner = InnerMatrix.Copy(false);
                newInner[x, y] = newElement;
                return new(newInner, toCopy: false);
            }

            /// <summary>
            /// Creates a new matrix with the specified row
            /// set to a new row
            /// </summary>
            public Matrix WithRow(int rowId, Matrix newRow)
            {
                var newInner = InnerMatrix.Copy(false);
                WithRow(newInner, rowId, newRow);
                return new(newInner, toCopy: false);
            }

            /// <summary>
            /// Creates a new matrix with the specified row
            /// set to a new row
            /// </summary>
            private static void WithRow(GenTensor newInner, int rowId, Matrix newRow)
            {
                if (!newRow.IsRowVector)
                    throw new InvalidMatrixOperationException(
                        $"A row vector is expected, and `{newRow.Stringize()}` is {newRow.RowCount}x{newRow.ColumnCount}");
                for (int i = 0; i < newInner.Shape[1]; i++)
                    newInner[rowId, i] = newRow[0, i];
            }

            /// <summary>
            /// Creates a new matrix with the specified column
            /// set to a new column
            /// </summary>
            public Matrix WithColumn(int colId, Matrix newCol)
            {
                var newInner = InnerMatrix.Copy(false);
                WithColumn(newInner, colId, newCol);
                return new(newInner, toCopy: false);
            }

            /// <summary>
            /// Creates a new matrix with the specified column
            /// set to a new column
            /// </summary>
            private static void WithColumn(GenTensor newInner, int colId, Matrix newCol)
            {
                if (!newCol.IsVector)
                    throw new InvalidMatrixOperationException(
                        $"A column vector is expected, and `{newCol.Stringize()}` is {newCol.RowCount}x{newCol.ColumnCount}");
                for (int i = 0; i < newInner.Shape[0]; i++)
                    newInner[i, colId] = newCol[i];
            }

            /// <summary>
            /// Returns a new matrix/vector of the same shape,
            /// but with each element replaced by the user.
            /// </summary>
            /// <param name="elementByIndex">
            /// Takes 2 ints which are row number and column
            /// number of an element, and the current element
            /// as the third argument.
            /// </param>
            /// <example>
            /// <code>
            /// var re = O_4.With
            ///     ((rowId, colId, element) => (rowId, colId, element) switch
            ///     {
            ///         (0, 1, _) => 1,
            ///         (1, 2, _) => 2,
            ///         (>1, 3, _) => 6,
            ///         (var a, var b, _) when a + b &lt; 3 => 8,
            ///         _ => element
            ///     });
            /// Console.WriteLine(re.ToString(multilineFormat: true));
            /// </code>
            /// The output is going to be:
            /// <code>
            /// Matrix[4 x 4]
            /// 8   1   8   0
            /// 8   8   2   0
            /// 8   0   0   6
            /// 0   0   0   6
            /// </code>
            /// </example>
            /// <returns>
            /// A new matrix or vector with the same shape
            /// (row count and column count).
            /// </returns>
            public Matrix With(Func<int, int, Entity, Entity> elementByIndex)
            {
                var newInner = InnerMatrix.Copy(false);
                for (int x = 0; x < RowCount; x++)
                    for (int y = 0; y < ColumnCount; y++)
                        newInner[x, y] = elementByIndex(x, y, newInner[x, y]);
                return new(newInner, toCopy: false);
            }

            /// <summary>
            /// Finds a tensor product of two matrices
            /// https://en.wikipedia.org/wiki/Tensor_product
            /// </summary>
            public static Matrix TensorProduct(Matrix a, Matrix b)
                => MathS.ZeroMatrix(a.RowCount * b.RowCount, a.ColumnCount * b.ColumnCount)
                    .With((x, y, _) => a[x / b.RowCount, y / b.ColumnCount] * b[x % b.RowCount, y % b.ColumnCount]);

            /// <summary>
            /// Gets a string representation of the
            /// given matrix/vector. If true is
            /// passed, it will format the inner matrix
            /// with new lines and paddings to make it
            /// look like a matrix in plain monospace
            /// text.
            /// </summary>
            /// <param name="multilineFormat">
            /// Whether to format it into a matrix
            /// format. If false is passed, it will
            /// return the same as normal <see cref="ToString()"/>.
            /// </param>
            public string ToString(bool multilineFormat)
                => multilineFormat ? InnerMatrix.ToString() : ToString();
        }
        #endregion
    }
}
