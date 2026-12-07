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
        var standard = db.SeatCategories.Single(c => c.Name == "Standard");
        var premium  = db.SeatCategories.Single(c => c.Name == "Premium");
        var couple   = db.SeatCategories.Single(c => c.Name == "Couple");

        const string KV = "Klang Valley";

        Cinema[] cinemas =
        [
            new() { Name = "Cinema Setapak",     Address = "Jalan Genting Kelang, 53300 Setapak", State = "Kuala Lumpur", Phone = "0341234567" },
            new() { Name = "Cinema Georgetown",  Address = "Jalan Burma, 10050 George Town",      State = "Penang",       Phone = "0421234567" },

            // Klang Valley
            new() { Name = "KSL Klang (New)",                  State = KV, Address = "KSL Esplanade Mall, Persiaran Bestari 2/KS09, Bandar Bestari, 41200 Klang, Selangor" },
            new() { Name = "Pavilion Damansara Heights (New)", State = KV, Address = "Pavilion Damansara Heights, Jalan Damanlela, Damansara Heights, 50490 Kuala Lumpur" },
            new() { Name = "Pavilion Kuala Lumpur",            State = KV, Address = "Pavilion Kuala Lumpur, 168 Jalan Bukit Bintang, 55100 Kuala Lumpur" },
            new() { Name = "Sunway Square",                    State = KV, Address = "Sunway Square, Jalan Universiti, Bandar Sunway, 47500 Subang Jaya, Selangor" },
            new() { Name = "Sunway Pyramid",                   State = KV, Address = "Sunway Pyramid, 3 Jalan PJS 11/15, Bandar Sunway, 47500 Subang Jaya, Selangor" },
            new() { Name = "1 Utama",                          State = KV, Address = "1 Utama Shopping Centre, 1 Lebuh Bandar Utama, 47800 Petaling Jaya, Selangor" },
            new() { Name = "Alamanda",                         State = KV, Address = "Alamanda Shopping Centre, Jalan Alamanda, Presint 1, 62000 Putrajaya" },
            new() { Name = "1 Shamelin",                       State = KV, Address = "1 Shamelin Shopping Centre, Jalan 4/91, Taman Shamelin Perkasa, 56100 Kuala Lumpur" },
            new() { Name = "Ampang Point",                     State = KV, Address = "Ampang Point Shopping Centre, Jalan Mamanda 3, 68000 Ampang, Selangor" },
            new() { Name = "AU2 Setiawangsa",                  State = KV, Address = "AU2 Setiawangsa, Jalan Taman Setiawangsa, 54200 Kuala Lumpur" },
            new() { Name = "Bukit Raja",                       State = KV, Address = "Bukit Raja Shopping Centre, Persiaran Bukit Raja 2, 41150 Klang, Selangor" },
            new() { Name = "Bukit Tinggi",                     State = KV, Address = "AEON Bukit Tinggi, Persiaran Batu Nilam 1/KS6, Bandar Bukit Tinggi 2, 41200 Klang, Selangor" },
            new() { Name = "Central i-City",                   State = KV, Address = "Central i-City, No. 1 Persiaran Multimedia, i-City, 40000 Shah Alam, Selangor" },
            new() { Name = "Cheras Selatan",                   State = KV, Address = "AEON Cheras Selatan, Lebuh Tun Hussein Onn, 43200 Cheras, Selangor" },
            new() { Name = "DPulze Cyberjaya",                 State = KV, Address = "DPulze Shopping Centre, Lingkaran Cyber Point Timur, Cyber 12, 63000 Cyberjaya, Selangor" },
            new() { Name = "Jaya Seksyen 14",                  State = KV, Address = "Jaya Shopping Centre, Jalan Semangat, Seksyen 14, 46100 Petaling Jaya, Selangor" },
            new() { Name = "Kepong",                           State = KV, Address = "AEON Metro Prima Kepong, Jalan Metro Prima, 52100 Kepong, Kuala Lumpur" },
            new() { Name = "Mines",                            State = KV, Address = "The Mines Shopping Mall, Jalan Dulang, Mines Resort City, 43300 Seri Kembangan, Selangor" },
            new() { Name = "Pavilion Bukit Jalil",             State = KV, Address = "Pavilion Bukit Jalil, Persiaran Jalil 8, Bukit Jalil, 57000 Kuala Lumpur" },
            new() { Name = "Rawang",                           State = KV, Address = "AEON Rawang Anggun, Persiaran Anggun, 48000 Rawang, Selangor" },
            new() { Name = "SetiaWalk Puchong",                State = KV, Address = "SetiaWalk, Persiaran Wawasan, Pusat Bandar Puchong, 47160 Puchong, Selangor" },
            new() { Name = "Strand Kota Damansara",            State = KV, Address = "The Strand Mall, Jalan PJU 5/22, Kota Damansara, 47810 Petaling Jaya, Selangor" },
            new() { Name = "Sunway Putra",                     State = KV, Address = "Sunway Putra Mall, 100 Jalan Putra, 50350 Kuala Lumpur" },
            new() { Name = "Sunway Velocity",                  State = KV, Address = "Sunway Velocity Mall, Lingkaran SV, 55100 Kuala Lumpur" },
            new() { Name = "Suria KLCC",                       State = KV, Address = "Suria KLCC, Kuala Lumpur City Centre, 50088 Kuala Lumpur" },
            new() { Name = "Sunway Wangsa Mall",               State = KV, Address = "Wangsa Walk Mall, Jalan Wangsa Perdana 1, Wangsa Maju, 53300 Kuala Lumpur" },
        ];

        // Only add cinemas that are not in the database yet (safe to run on an existing DB)
        var existing = db.Cinemas.Select(c => c.Name).ToHashSet();
        var added = cinemas.Where(c => !existing.Contains(c.Name)).ToList();
        if (added.Count == 0) return;

        foreach (var cinema in added)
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

        db.Cinemas.AddRange(added);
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
    // Rolling demo data: runs on EVERY startup and tops up the next 7 days
    // (starting today), so every date tab always has showtimes.
    // A hall that already has a showtime on a day is left alone, so showtimes
    // created by the admin are never duplicated or changed.
    // 4 slots per hall per day, Now Showing movies rotated.
    // ------------------------------------------------------------------------
    private static void SeedShowtimes(DB db)
    {
        var movies = db.Movies.Where(m => m.Status == MovieStatus.NowShowing).OrderBy(m => m.Id).ToList();
        var halls = db.Halls.Where(h => h.Seats.Any()).OrderBy(h => h.Id).ToList();
        var categories = db.SeatCategories.ToList();
        if (movies.Count == 0 || halls.Count == 0) return;

        var today = DateTime.Today;
        var end = today.AddDays(7);

        // (hall, day) pairs that already have at least one showtime
        var taken = db.Showtimes.Where(s => s.StartTime >= today && s.StartTime < end)
                                .Select(s => new { s.HallId, s.StartTime })
                                .AsEnumerable()
                                .Select(s => (s.HallId, s.StartTime.Date))
                                .ToHashSet();

        TimeSpan[] slots = [new(11, 0, 0), new(14, 30, 0), new(18, 0, 0), new(21, 30, 0)];

        for (int d = 0; d < 7; d++)
        {
            var day = today.AddDays(d);
            var dayNo = day.DayOfYear;   // same day -> same rotation, whenever it is seeded

            for (int h = 0; h < halls.Count; h++)
            {
                if (taken.Contains((halls[h].Id, day))) continue;

                for (int s = 0; s < slots.Length; s++)
                {
                    var movie = movies[(h + s + dayNo) % movies.Count];
                    var start = day.Add(slots[s]);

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
