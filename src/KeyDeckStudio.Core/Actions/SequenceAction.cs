namespace KeyDeckStudio.Core.Actions;

/// <summary>Executes a small, flat list of reviewed actions in order.</summary>
public sealed class SequenceAction : BindingAction
{
    /// <summary>Minimum useful number of steps in a sequence.</summary>
    public const int MinimumActionCount = 2;

    /// <summary>Maximum number of steps in one sequence.</summary>
    public const int MaximumActionCount = 8;

    /// <summary>Largest combined delay accepted in one sequence.</summary>
    public const int MaximumTotalDelayMilliseconds = 30_000;

    /// <summary>Initializes a bounded, non-nested sequence.</summary>
    /// <param name="actions">Reviewed leaf actions in execution order.</param>
    public SequenceAction(IEnumerable<BindingAction> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var actionArray = actions.ToArray();
        ArgumentOutOfRangeException.ThrowIfLessThan(actionArray.Length, MinimumActionCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(actionArray.Length, MaximumActionCount);
        if (actionArray.Any(action => action is null or SequenceAction))
        {
            throw new ArgumentException("Sequences accept non-null leaf actions only.", nameof(actions));
        }

        var totalDelayMilliseconds = actionArray
            .OfType<DelayAction>()
            .Sum(action => action.Milliseconds);
        if (totalDelayMilliseconds > MaximumTotalDelayMilliseconds)
        {
            throw new ArgumentException(
                "The total sequence delay exceeds the safety boundary.",
                nameof(actions));
        }

        var textIndexes = actionArray
            .Select((action, index) => (action, index))
            .Where(item => item.action is InsertTextAction)
            .Select(item => item.index)
            .ToArray();
        if (textIndexes.Length > 1 || textIndexes is [not 0])
        {
            throw new ArgumentException(
                "A sequence may contain one text action, and it must be the first step.",
                nameof(actions));
        }

        Actions = Array.AsReadOnly(actionArray);
    }

    /// <summary>Gets the immutable reviewed actions in execution order.</summary>
    public IReadOnlyList<BindingAction> Actions { get; }

    /// <summary>Gets whether the first action inserts text into the foreground application.</summary>
    public bool StartsWithText => Actions[0] is InsertTextAction;
}
