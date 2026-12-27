namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Delegate for applying configuration to a blueprint's instance config.
/// </summary>
/// <param name="config">The config for the creation operation.</param>
public delegate void BlueprintConfigAction(IBlueprintInstanceConfig config);

/// <summary>
///     Delegate for blueprints after the subject value is created, allowing modification of the created value.
/// </summary>
/// <typeparam name="TSubject">The type of the subject having been created.</typeparam>
/// <param name="config">The config for the creation operation.</param>
/// <param name="subject">The newly-created subject instance.</param>
public delegate void BlueprintSubjectAction<in TSubject>(IBlueprintInstanceConfig config, TSubject subject);

/// <summary>
///     Delegate for transforming a blueprint's subject value after creation, allowing modification of eg. immutable
///     subjects.
/// </summary>
/// <typeparam name="TSubject">The type of the subject having been created.</typeparam>
/// <param name="config">The config for the creation operation.</param>
/// <param name="subject">The newly-created subject instance, passed by reference.</param>
public delegate TSubject BlueprintSubjectTransformer<TSubject>(IBlueprintInstanceConfig config, TSubject subject);

/// <summary>
///     Represents a factory to create initial instances of a blueprint subject type.
/// </summary>
/// <typeparam name="TSubject">The type of the subject.</typeparam>
/// <param name="config">The instance configuration.</param>
/// <returns>The created instance of the subject type.</returns>
public delegate TSubject BlueprintSubjectFactory<out TSubject>(IBlueprintInstanceConfig config);
