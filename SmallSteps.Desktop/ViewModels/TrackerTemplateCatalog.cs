// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Domain.Fields;

/// <summary>
/// Describes one built-in tracker template. Field definitions are created fresh for every use.
/// </summary>
public sealed class TrackerTemplateDefinition
{
    public TrackerTemplateDefinition(
        string name,
        string suggestedTrackerName,
        string icon,
        string description,
        string helpText,
        IReadOnlyList<(string FieldName, FieldType Type)> fields)
    {
        Name = name;
        SuggestedTrackerName = suggestedTrackerName;
        Icon = icon;
        Description = description;
        HelpText = helpText;
        Fields = fields?.ToArray() ?? throw new ArgumentNullException(nameof(fields));
    }

    public string Name { get; }
    public string SuggestedTrackerName { get; }
    public string Icon { get; }
    public string Description { get; }
    public string HelpText { get; }
    public IReadOnlyList<(string FieldName, FieldType Type)> Fields { get; }

    public IReadOnlyList<FieldDefinition> CreateFields()
    {
        return Fields
            .Select((field, index) => new FieldDefinition(field.FieldName, field.Type, index))
            .ToArray();
    }
}

/// <summary>
/// The first set of built-in templates. Templates are definitions, not shared tracker instances.
/// </summary>
public static class TrackerTemplateCatalog
{
    public const string BlankTemplateName = "Blank tracker";

    private static readonly IReadOnlyList<TrackerTemplateDefinition> BuiltInTemplates =
    [
        new TrackerTemplateDefinition(
            BlankTemplateName,
            string.Empty,
            "✨",
            string.Empty,
            "Start with a simple Notes field and customize it yourself.",
            [("Notes", FieldType.Text)]),
        new TrackerTemplateDefinition(
            "Vocalisation",
            "Vocalisation",
            "🗣️",
            "A place to record vocal practice sessions and observations.",
            "Includes practice status, duration and personal notes.",
            [
                ("Practice completed?", FieldType.Checkbox),
                ("Duration", FieldType.Duration),
                ("Session notes", FieldType.Text)
            ])
    ];

    public static IReadOnlyList<TrackerTemplateDefinition> All => BuiltInTemplates;

    public static TrackerTemplateDefinition GetByName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return BuiltInTemplates.FirstOrDefault(
                template => string.Equals(template.Name, name, StringComparison.Ordinal))
            ?? throw new ArgumentException("The selected tracker template does not exist.", nameof(name));
    }
}
