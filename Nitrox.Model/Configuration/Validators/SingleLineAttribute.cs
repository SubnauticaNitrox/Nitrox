using System;
using System.ComponentModel.DataAnnotations;

namespace Nitrox.Model.Configuration.Validators;

/// <summary>Validates a value doesn't contain newline characters.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class SingleLineAttribute : ValidationAttribute
{
    public SingleLineAttribute()
    {
        ErrorMessage = "Variable '{0}' must not contain newlines.";
    }

    public override bool IsValid(object value)
    {
        if (value is not string str)
        {
            return true;
        }
        return !str.ContainsNewLines();
    }
}
