using Paraplan.Parsers.Vsu.Discovery;

namespace Paraplan.Parsers.Vsu.Tests.Discovery;

public class KindClassifierTests
{
    [Theory]
    [InlineData("Расписание занятий с 30.11.-5.12.2026", ScheduleKind.Classes)]
    [InlineData("Расписание с 7.12", ScheduleKind.Classes)]
    [InlineData("Расписание общее", ScheduleKind.Classes)]
    [InlineData("Изменение в расписании занятий на неделю 4 курс 23Пс1з 30.11.2026-05.12.2026", ScheduleKind.Classes)]
    [InlineData("Schedule Masters programme 12 week 30.11.2026-05.12.26", ScheduleKind.Classes)]
    [InlineData("Расписание зачётов 1 курс", ScheduleKind.Credits)]
    [InlineData("Расписание зачетов 1 полугодие 1 курс", ScheduleKind.Credits)]
    [InlineData("Расписание зачета по практике 22 ЛОМК.xlsx", ScheduleKind.Credits)]
    [InlineData("Диф. зач. практика заочное", ScheduleKind.Credits)]
    [InlineData("Расписание экзаменов 1 полугодие 1 курс", ScheduleKind.Exams)]
    [InlineData("График защиты курсовых работ БФ 4 курс", ScheduleKind.Defenses)]
    [InlineData("Расписание защиты курсовых работ 1 полугодие", ScheduleKind.Defenses)]
    [InlineData("График образовательного процесса 2026-2027", ScheduleKind.Calendar)]
    [InlineData("Положение о студенческом самоуправлении", ScheduleKind.Unknown)]
    public void Classifies_by_title(string title, ScheduleKind expected)
    {
        Assert.Equal(expected, KindClassifier.Classify(title));
    }
}
