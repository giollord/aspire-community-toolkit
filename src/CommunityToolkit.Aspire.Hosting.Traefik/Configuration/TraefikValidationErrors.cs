// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;

namespace CommunityToolkit.Aspire.Hosting.Traefik;

/// <summary>
/// Collects the problems found while validating the Traefik configuration of an application, so they are reported
/// together instead of one per run.
/// </summary>
internal sealed class TraefikValidationErrors
{
    private readonly List<ValidationResult> _errors = [];

    /// <summary>
    /// Gets a value indicating whether any problem was found.
    /// </summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// Records a problem.
    /// </summary>
    /// <param name="message">What is wrong, as a full sentence.</param>
    public void Add(string message) => _errors.Add(new ValidationResult(message));

    /// <summary>
    /// Records the result of a validation, if it failed.
    /// </summary>
    /// <param name="result">The result; <see cref="ValidationResult.Success"/> records nothing.</param>
    /// <returns><see langword="true"/> when the validation passed.</returns>
    public bool Add(ValidationResult? result)
    {
        // ValidationResult.Success is null.
        if (result is null)
        {
            return true;
        }

        _errors.Add(result);
        return false;
    }

    /// <summary>
    /// Throws when any problem was found, with all of them in the message.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// One or more problems were found. With one, the message is that problem; with several, it lists them.
    /// </exception>
    public void ThrowIfAny()
    {
        switch (_errors.Count)
        {
            case 0:
                return;
            case 1:
                throw new InvalidOperationException(_errors[0].ErrorMessage);
            default:
                var lines = _errors.Select(e => $"- {e.ErrorMessage}");
                throw new InvalidOperationException(
                    $"The Traefik configuration has {_errors.Count} problems:{Environment.NewLine}{string.Join(Environment.NewLine, lines)}");
        }
    }
}
