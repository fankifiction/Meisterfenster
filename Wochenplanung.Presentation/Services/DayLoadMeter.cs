namespace Wochenplanung.Presentation.Services;

public static class DayLoadMeter
{
    public static double Fill(int taskCount) => Math.Clamp(taskCount / 5.0, 0, 1);

    public static int CountTasksOnDay(IEnumerable<Wochenplanung.Domain.Entities.WorkTask> tasks, DateTime day)
    {
        var date = day.Date;
        var count = 0;
        foreach (var task in tasks)
        {
            var start = task.StartDate.Date;
            var end = (task.EndDate ?? task.StartDate).Date;
            if (start <= date && date <= end)
                count++;
        }
        return count;
    }
}
