// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using SmallSteps.Desktop.ViewModels;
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
}
