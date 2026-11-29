namespace CinemaTicketingSystem;

// ============================================================================
// Sample data for development & demonstration.
// Each section only runs when its table is EMPTY, so it is safe on every start.
// Each PIC can add / improve the sample data for their own module here.
// To reset everything:  dotnet ef database drop  then run the app again.
// ============================================================================
public static class Seeder
{
    public const string DefaultPassword = "Pass@123";

    public static void Seed(DB db, Helper hp)
    {
        SeedUsers(db, hp);
        SeedGenres(db);
        SeedSeatCategories(db);
        SeedCinemas(db);
        SeedMovies(db);
        SeedShowtimes(db);
    }

    // ------------------------------------------------------------------------
    // Users (PIC: Yong Qiyuan)
    // ------------------------------------------------------------------------
    private static void SeedUsers(DB db, Helper hp)
    {
        if (db.Users.Any()) return;

        var hash = hp.HashPassword(DefaultPassword);

        db.Admins.AddRange(
            new Admin { Email = "admin@cinema.com", Name = "System Admin", Hash = hash, Phone = "0123456789" }
        );

        db.Members.AddRange(
            new Member { Email = "member1@cinema.com", Name = "Alice Tan", Hash = hash, Phone = "0121111111", IsEmailVerified = true },
            new Member { Email = "member2@cinema.com", Name = "Benjamin Lee", Hash = hash, Phone = "0122222222", IsEmailVerified = true },
            new Member { Email = "member3@cinema.com", Name = "Chloe Lim", Hash = hash, Phone = "0123333333", IsEmailVerified = false }
        );

        db.SaveChanges();
    }

    // ------------------------------------------------------------------------
    // Genres & Seat Categories (PIC: Erica Wong Xiao Yun)
    // ------------------------------------------------------------------------
    private static void SeedGenres(DB db)
    {
        if (db.Genres.Any()) return;

        string[] names = ["Action", "Animation", "Comedy", "Drama", "Horror", "Romance", "Sci-Fi", "Thriller"];
        db.Genres.AddRange(names.Select(n => new Genre { Name = n }));
        db.SaveChanges();
    }

    private static void SeedSeatCategories(DB db)
    {
        if (db.SeatCategories.Any()) return;

        db.SeatCategories.AddRange(
            new SeatCategory { Name = "Standard", DefaultPrice = 18.00m, Color = "#0d6efd" },
            new SeatCategory { Name = "Premium",  DefaultPrice = 25.00m, Color = "#fd7e14" },
            new SeatCategory { Name = "Couple",   DefaultPrice = 40.00m, Color = "#d63384" }
        );
        db.SaveChanges();
    }

    // ------------------------------------------------------------------------
    // Cinemas, Halls & Seats (PIC: Erica Wong Xiao Yun)
    // Layout: rows A-E Standard, F-G Premium, H Couple
    // ------------------------------------------------------------------------
    private static void SeedCinemas(DB db)
    {
        if (db.Cinemas.Any()) return;

        var standard = db.SeatCategories.Single(c => c.Name == "Standard");
        var premium  = db.SeatCategories.Single(c => c.Name == "Premium");
        var couple   = db.SeatCategories.Single(c => c.Name == "Couple");

        Cinema[] cinemas =
        [
            new() { Name = "Cinema Setapak",     Address = "Jalan Genting Kelang, 53300 Setapak", State = "Kuala Lumpur", Phone = "0341234567" },
            new() { Name = "Cinema Georgetown",  Address = "Jalan Burma, 10050 George Town",      State = "Penang",       Phone = "0421234567" },
        ];

        foreach (var cinema in cinemas)
        {
            for (int h = 1; h <= 2; h++)
            {
                var hall = new Hall { Name = $"Hall {h}", Rows = 8, Columns = 10 };

                for (int r = 0; r < hall.Rows; r++)
                {
                    var row = ((char)('A' + r)).ToString();
                    var category = r <= 4 ? standard : r <= 6 ? premium : couple;

                    for (int c = 1; c <= hall.Columns; c++)
                    {
                        hall.Seats.Add(new Seat { Row = row, Number = c, SeatCategory = category });
                    }
                }

                cinema.Halls.Add(hall);
            }
        }

        db.Cinemas.AddRange(cinemas);
        db.SaveChanges();
    }

    // ------------------------------------------------------------------------
    // Movies (PIC: Erica Wong Xiao Yun) — fictional sample titles
    // ------------------------------------------------------------------------
    private static void SeedMovies(DB db)
    {
        if (db.Movies.Any()) return;

        var g = db.Genres.ToDictionary(x => x.Name);
        var today = DateOnly.FromDateTime(DateTime.Today);

        db.Movies.AddRange(
            new Movie { Title = "Starlight Odyssey",   Genre = g["Sci-Fi"],    DurationMinutes = 138, Classification = "P13", Language = "English", ReleaseDate = today.AddDays(-20), Status = MovieStatus.NowShowing, Description = "A crew of explorers travels beyond the edge of the galaxy to find a new home." },
            new Movie { Title = "The Last Kampung",    Genre = g["Drama"],     DurationMinutes = 112, Classification = "U",   Language = "Malay",   ReleaseDate = today.AddDays(-10), Status = MovieStatus.NowShowing, Description = "A heartwarming story of a family fighting to save their village." },
            new Movie { Title = "Midnight Express Lane", Genre = g["Action"],  DurationMinutes = 125, Classification = "18",  Language = "English", ReleaseDate = today.AddDays(-5),  Status = MovieStatus.NowShowing, Description = "An ex-courier is pulled back into one final high-speed delivery." },
            new Movie { Title = "Panda Patrol",        Genre = g["Animation"], DurationMinutes = 95,  Classification = "U",   Language = "English", ReleaseDate = today.AddDays(-3),  Status = MovieStatus.NowShowing, Description = "Three clumsy pandas become the unlikely guardians of the bamboo forest." },
            new Movie { Title = "Whispers in the Hall", Genre = g["Horror"],   DurationMinutes = 104, Classification = "18",  Language = "Cantonese", ReleaseDate = today.AddDays(14), Status = MovieStatus.ComingSoon, Description = "Students staying late at school discover they are not alone." },
            new Movie { Title = "Love in Bukit Bintang", Genre = g["Romance"], DurationMinutes = 118, Classification = "P13", Language = "Mandarin", ReleaseDate = today.AddDays(21), Status = MovieStatus.ComingSoon, Description = "Two strangers keep meeting by chance in the heart of Kuala Lumpur." },
            new Movie { Title = "Office Chaos",        Genre = g["Comedy"],    DurationMinutes = 99,  Classification = "P13", Language = "English", ReleaseDate = today.AddDays(-90), Status = MovieStatus.Ended,      Description = "A team of interns accidentally takes over the company." }
        );
        db.SaveChanges();
    }

    // ------------------------------------------------------------------------
    // Showtimes & Prices (PIC: Erica Wong Xiao Yun)
    // Next 7 days, 4 slots per hall per day, Now Showing movies rotated.
    // ------------------------------------------------------------------------
    private static void SeedShowtimes(DB db)
    {
        if (db.Showtimes.Any()) return;

        var movies = db.Movies.Where(m => m.Status == MovieStatus.NowShowing).OrderBy(m => m.Id).ToList();
        var halls = db.Halls.OrderBy(h => h.Id).ToList();
        var categories = db.SeatCategories.ToList();
        if (movies.Count == 0 || halls.Count == 0) return;

        TimeSpan[] slots = [new(11, 0, 0), new(14, 30, 0), new(18, 0, 0), new(21, 30, 0)];

        for (int d = 0; d < 7; d++)
        {
            for (int h = 0; h < halls.Count; h++)
            {
                for (int s = 0; s < slots.Length; s++)
                {
                    var movie = movies[(h + s + d) % movies.Count];
                    var start = DateTime.Today.AddDays(d).Add(slots[s]);

                    var showtime = new Showtime
                    {
                        Movie = movie,
                        Hall = halls[h],
                        StartTime = start,
                        EndTime = start.AddMinutes(movie.DurationMinutes),
                        Status = ShowtimeStatus.Scheduled,
                    };

                    foreach (var c in categories)
                    {
                        showtime.Prices.Add(new ShowtimePrice { SeatCategory = c, Price = c.DefaultPrice });
                    }

                    db.Showtimes.Add(showtime);
                }
            }
        }

        db.SaveChanges();
    }

    // ------------------------------------------------------------------------
    // Bookings & Tickets (PIC: Loong Qian Xing)
    // TODO: add sample bookings (incl. past ones) for reports & charts.
    // ------------------------------------------------------------------------
}
