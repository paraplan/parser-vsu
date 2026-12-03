using Paraplan.Parsers.Vsu.Parsing;

namespace Paraplan.Parsers.Vsu.Tests.Parsing;

public class StudyFormTests
{
    [Theory]
    [InlineData("26ДО1д", StudyForm.FullTime)]
    [InlineData("25БХ2тд", StudyForm.FullTime)]
    [InlineData("26ДЗ1д_АНГЛ", StudyForm.FullTime)]
    [InlineData("23ПИнж1з", StudyForm.PartTime)]
    [InlineData("26Пр1зс", StudyForm.PartTime)]
    [InlineData("Группа без суффикса", StudyForm.Unknown)]
    public void Reads_group_name(string name, StudyForm expected)
    {
        Assert.Equal(expected, StudyForms.FromGroupName(name));
    }

    [Theory]
    [InlineData("Дневная форма получения образования", StudyForm.FullTime)]
    [InlineData("Заочная форма получения образования", StudyForm.PartTime)]
    [InlineData("Full-time education", StudyForm.FullTime)]
    [InlineData("Дистанционная форма получения образования", StudyForm.PartTime)]
    [InlineData("Факультет: Педагогический", StudyForm.Unknown)]
    public void Reads_file_header(string text, StudyForm expected)
    {
        Assert.Equal(expected, StudyForms.FromHeader(text));
    }
}
