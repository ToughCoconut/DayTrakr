namespace DayCounterWidget;

static class Milestones
{
    private static readonly Dictionary<int, string> Messages = new()
    {
        [7] = "One Week!!! Let's Go!",
        [14] = "2 WEEKS?! You are on fire 🔥",
        [21] = "3 weeks strong! A habit is born 💪",
        [28] = "4 weeks down! Look at you go 🚀",
        [35] = "5 weeks. You're making this look easy 😎",
        [42] = "6 weeks! Unstoppable at this point ⚡",
        [49] = "7 weeks. Seven! Who even are you?! 🤩",

        [30] = "ONE MONTH!!! 🎉 A whole month, you did that!",
        [60] = "2 months in. This isn't luck anymore, it's you 🌱",
        [90] = "90 DAYS! A full quarter. Legendary status 🏆",
        [100] = "Triple digits!!! 💯 100 days!",
        [180] = "Half a year?! 🌟 Six months of showing up",
        [270] = "9 months. You've grown something real here 🌳",
        [365] = "ONE. WHOLE. YEAR. 🎂🎉 Absolutely incredible",
    };

    public static string MessageFor(int days) => Messages.TryGetValue(days, out var message) ? message : "";
}
