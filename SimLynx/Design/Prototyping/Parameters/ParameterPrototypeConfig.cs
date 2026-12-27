using Autofac.Core;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Parameters;

/// <summary>
/// A prototype config which configures an Autofac injection parameter.
/// </summary>
/// <param name="slot">The slot this config belongs to.</param>
public class ParameterPrototypeConfig(IPrototypeConfigSlot slot) : ValuePrototypeConfigBase<Parameter>(slot)
{
    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        if (!this.TryCreateProvider(out var paramProvider))
        {
            return false;
        }

        // parameters must be in place before the subject is resolved
        builder.ConfigurePreCreate(config => config.AddParameters(paramProvider.Invoke()));
        return true;
    }
}
