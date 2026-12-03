namespace Tester
{
    internal static class SentenceGenerator
    {
        private static readonly string[] Subjects = ["The engineer", "A curious student", "The delivery driver", "A friendly neighbour", "The research team", "A careful technician", "The gardener", "A young musician", "The office manager", "A local historian"];
        private static readonly string[] Actions = ["examined the equipment", "checked the schedule", "prepared a detailed report", "discovered an unexpected problem", "completed the daily tasks", "reviewed the latest results", "organised the documents", "tested a new idea", "recorded the observations", "answered a difficult question"];
        private static readonly string[] Endings = ["before breakfast", "during the afternoon", "with great care", "without any difficulty", "at the end of the day", "while everyone waited", "after a short break", "on a quiet morning", "before the meeting began", "despite the busy schedule"];

        internal static string Next()
        {
            return $"{Subjects[Random.Shared.Next(Subjects.Length)]} {Actions[Random.Shared.Next(Actions.Length)]} {Endings[Random.Shared.Next(Endings.Length)]}.";
        }
    }
}
