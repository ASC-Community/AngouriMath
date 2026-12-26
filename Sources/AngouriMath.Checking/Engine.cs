//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity.Number;

namespace AngouriMath.Checking;

/// <summary>All that a check asks the engine to work out. No other file of this project does. A test holds on to that.</summary>
/// <remarks>
/// The engine rounds, and it can be wrong. So nothing that it works out may be a part of a claim that is proved or refuted, unless it is named there. This is what it is used for:
/// <see cref="Value"/> is for <see cref="CheckStatus.CheckedByNumbers"/>, for what is named as left out, and for the text of such a number. Nothing is proved or refuted by it.
/// </remarks>
internal static class Engine
{
    /// <summary>The number that the engine has for an entity, or null if it has none.</summary>
    public static Complex? Value(Entity e) => e.Evaled is Complex { IsFinite: true } value ? value : null;
}
