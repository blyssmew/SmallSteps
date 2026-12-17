// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using SmallSteps.Desktop.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Domain.Fields;

public sealed class TrackerTemplateCatalogTest
{
    [Fact]
    public void VocalisationTemplate_ShouldCreateExpectedFieldsWithIndependentIdentifiers()
    {
        TrackerTemplateDefinition template = TrackerTemplateCatalog.GetByName("Vocalisation");

        var firstCopy = template.CreateFields();
        var secondCopy = template.CreateFields();

        Assert.Collection(
            firstCopy,
            field =>
            {
                Assert.Equal("Practice completed?", field.Name);
                Assert.Equal(FieldType.Checkbox, field.Type);
                Assert.Equal(0, field.DisplayOrder);
            },
            field =>
            {
                Assert.Equal("Duration", field.Name);
                Assert.Equal(FieldType.Duration, field.Type);
                Assert.Equal(1, field.DisplayOrder);
            },
            field =>
            {
                Assert.Equal("Session notes", field.Name);
                Assert.Equal(FieldType.Text, field.Type);
                Assert.Equal(2, field.DisplayOrder);
            });

        Assert.All(firstCopy, field =>
            Assert.DoesNotContain(secondCopy, other => other.Id == field.Id));
    }

    [Fact]
    public void BlankTemplate_ShouldStartWithOneNotesField()
    {
        var fields = TrackerTemplateCatalog.GetByName(TrackerTemplateCatalog.BlankTemplateName)
            .CreateFields();

        FieldDefinition field = Assert.Single(fields);
        Assert.Equal("Notes", field.Name);
        Assert.Equal(FieldType.Text, field.Type);
        Assert.Equal(0, field.DisplayOrder);
    }
    [Fact]
    public void TemplateDefinition_ShouldCopyInputsAndRejectNullFields()
    {
        List<(string FieldName, FieldType Type)> suppliedFields =
        [
            ("Notes", FieldType.Text),
            ("Minutes", FieldType.Duration)
        ];

        TrackerTemplateDefinition definition = new(
            "Custom",
            "Suggested",
            "🧪",
            "Description",
            "Help",
            suppliedFields);

        suppliedFields.Clear();

        Assert.Equal("Custom", definition.Name);
        Assert.Equal("Suggested", definition.SuggestedTrackerName);
        Assert.Equal("🧪", definition.Icon);
        Assert.Equal("Description", definition.Description);
        Assert.Equal("Help", definition.HelpText);
        Assert.Equal(2, definition.Fields.Count);
        Assert.Equal(new[] { 0, 1 }, definition.CreateFields().Select(field => field.DisplayOrder));
        Assert.Throws<ArgumentNullException>(() => new TrackerTemplateDefinition(
            "Custom", "Suggested", "🧪", "Description", "Help", null!));
    }

    [Fact]
    public void GetByName_ShouldRejectBlankAndUnknownTemplateNames()
    {
        Assert.Throws<ArgumentNullException>(() => TrackerTemplateCatalog.GetByName(null!));
        Assert.Throws<ArgumentException>(() => TrackerTemplateCatalog.GetByName(string.Empty));
        Assert.Throws<ArgumentException>(() => TrackerTemplateCatalog.GetByName("   "));
        Assert.Throws<ArgumentException>(() => TrackerTemplateCatalog.GetByName("vocalisation"));
    }

}