
// Điều phối quá trình seed
namespace RaWMVC.Seeders
{
    public class SeedOptions
    {
        public int RandomSeed { get; set; } = 2027; // Hỗ trợ tái tạo dữ liệu ngẫu nhiên nhất quán

        // Identity
        public int AdminCount { get; set; } = 2;
        public int AuthorCount { get; set; } = 30;
        public int ReaderCount { get; set; } = 118;

        public int UserCount =>
            AdminCount + AuthorCount + ReaderCount; // Tự động tính tổng số tài khoản

        // Categories
        public int GenreCount { get; set; } = 15;
        public int TagCount { get; set; } = 60;
        public int StatusCount { get; set; } = 3;

        // Stories
        public int StoryCount { get; set; } = 120;
        public int ChapterCount { get; set; } = 1200;
        public int FeaturedStoryCount { get; set; } = 10; //Số truyện được đầu tư nội dung chính

        // Interactions
        public int CommentCount { get; set; } = 3500;
        public int LikeCount { get; set; } = 15000;
        public int ChapterReadCount { get; set; } = 60000;
        public int FollowCount { get; set; } = 2000;

        // Library
        public int ReadingListCount { get; set; } = 250;
        public int ReadingListStoryCount { get; set; } = 1500;
        public int LibraryStoryCount { get; set; } = 2000;

        // Community
        public int PostCount { get; set; } = 300;
        public int ReplyCount { get; set; } = 1200;

        // Notifications and reports
        public int NotificationCount { get; set; } = 8000;
        public int ReportCount { get; set; } = 50;

        // Activity history
        public int HistoryMonths { get; set; } = 18; // Lịch sử hoạt động trong 18 tháng

        // Performance
        public int BatchSize { get; set; } = 1000; // Số bản ghi dự kiến xử lý mỗi đợt = 1.000
    }
}
