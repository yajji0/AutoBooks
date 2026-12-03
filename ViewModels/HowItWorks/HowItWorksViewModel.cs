namespace AutoBooks.ViewModels.HowItWorks
{
    public class HowItWorksViewModel
    {
        public int TotalBooks { get; set; }

        public int TotalBranches { get; set; }

        public List<BranchInfoViewModel> Branches { get; set; } = new();
    }

    public class BranchInfoViewModel
    {
        public string Name { get; set; } = string.Empty;

        public string Address { get; set; } = string.Empty;

        public string Phone { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string TodayHours { get; set; } = string.Empty;

        public bool IsOpenNow { get; set; }
    }
}
