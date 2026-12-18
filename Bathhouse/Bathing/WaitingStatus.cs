using System.Linq.Expressions;
using System.Reflection;
using Bathhouse.Customers;
using Bathhouse.Network;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Bathhouse.Bathing;

/// <summary>
/// The character panel's status box for a waiting guest (docs/bathhouse.md "Waiting status"): "Waiting: check-in" and the hours it keeps waiting.
/// Uses the engine's <c>UiRegistration.AddCharacterStatus</c> when the running game has it, found by reflection so the mod still loads on a game
/// without it (where it shows nothing).
/// </summary>
public sealed class WaitingStatus(Func<BathhouseView?> view) : IUiExtension
{
    /// <summary>
    /// The engine's status record's full name.
    /// </summary>
    const string StatusType = "Meitou.Game.Ui.UiCharacterStatus";

    public string Id => BathhouseMod.Id + ".waiting";

    /// <summary>
    /// Whether the running game gave the status box a source (false on a game without the hook).
    /// </summary>
    public bool Hooked { get; private set; }

    public void Register(UiRegistration registration)
    {
        var assembly = typeof(UiRegistration).Assembly;
        var status = assembly.GetType(StatusType);
        if (status is null) return;

        var func = typeof(Func<,>).MakeGenericType(typeof(UiCharacterContext), status);
        var add = typeof(UiRegistration).GetMethod("AddCharacterStatus", BindingFlags.Public | BindingFlags.Instance, null, [func], null);
        if (add is null) return;

        add.Invoke(registration, [Source(status, func)]);
        Hooked = true;
    }

    /// <summary>
    /// The waiting guest's label, value and tooltip for the character <paramref name="id"/>, or null when it is not waiting.
    /// </summary>
    public string[]? For(CharacterId id) => view()?.WaitOf(id) is { } wait ? [wait.Label, wait.Value, wait.Tooltip] : null;

    /// <summary>
    /// The source the engine calls, built for its status record <paramref name="status"/>: <see cref="For"/> of the context's character, made into
    /// the record, or null.
    /// </summary>
    Delegate Source(Type status, Type func)
    {
        var context = Expression.Parameter(typeof(UiCharacterContext), "context");
        var parts = Expression.Variable(typeof(string[]), "parts");
        var id = Expression.Property(context, nameof(UiCharacterContext.Id));
        var made = Expression.New(status.GetConstructor([typeof(string), typeof(string), typeof(string)])!, Part(parts, 0), Part(parts, 1),
            Part(parts, 2));
        var body = Expression.Block(status, [parts],
            Expression.Assign(parts, Expression.Call(Expression.Constant(this), typeof(WaitingStatus).GetMethod(nameof(For))!, id)),
            Expression.Condition(Expression.Equal(parts, Expression.Constant(null, typeof(string[]))), Expression.Constant(null, status), made));
        return Expression.Lambda(func, body, context).Compile();
    }

    /// <summary>
    /// Element <paramref name="index"/> of <paramref name="parts"/>.
    /// </summary>
    static Expression Part(ParameterExpression parts, int index) => Expression.ArrayIndex(parts, Expression.Constant(index));
}
