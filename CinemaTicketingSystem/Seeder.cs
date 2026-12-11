using Microsoft.EntityFrameworkCore;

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

    public static void Seed(DB db, Helper hp, string webRoot)
    {
        SeedUsers(db, hp);
        SeedGenres(db);
        SeedSeatCategories(db);
        SeedCinemas(db);
        var addDemo = !db.Bookings.Any();

        if (addDemo) SeedDemoMembers(db, hp);
        SeedMovies(db);
        if (addDemo) SeedDemoMovies(db);
        SeedMovieImages(db, webRoot);
        SeedShowtimes(db);

        if (addDemo)
        {
            var rnd = new Random(2026);   // fixed seed
            using var tx = db.Database.BeginTransaction();   // all or nothing
            SeedDemoShowtimes(db, rnd);
            SeedDemoBookings(db, rnd);
            tx.Commit();
        }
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

            // Northern
            new() { Name = "Gurney Plaza",          State = "Penang", Address = "Gurney Plaza, Persiaran Gurney, 10250 George Town, Penang" },
            new() { Name = "Sunway Carnival",       State = "Penang", Address = "Sunway Carnival Mall, Jalan Todak, Seberang Jaya, 13700 Perai, Penang" },
            new() { Name = "Ipoh Parade",           State = "Perak", Address = "Ipoh Parade, Jalan Sultan Abdul Jalil, 30450 Ipoh, Perak" },
            new() { Name = "Aman Central",          State = "Kedah", Address = "Aman Central, Lebuhraya Darul Aman, 05100 Alor Setar, Kedah" },

            // Southern
            new() { Name = "Paradigm Mall JB",      State = "Johor", Address = "Paradigm Mall, Jalan Skudai, 81200 Johor Bahru, Johor" },
            new() { Name = "Mid Valley Southkey",   State = "Johor", Address = "The Mall, Mid Valley Southkey, Persiaran Southkey 1, 80150 Johor Bahru, Johor" },
            new() { Name = "Dataran Pahlawan",      State = "Melaka", Address = "Dataran Pahlawan Melaka Megamall, Jalan Merdeka, 75000 Melaka" },
            new() { Name = "Palm Mall Seremban",    State = "Negeri Sembilan", Address = "Palm Mall, Jalan Sungai Ujong, 70200 Seremban, Negeri Sembilan" },

            // East Malaysia
            new() { Name = "Imago KK",              State = "Sabah", Address = "Imago Shopping Mall, KK Times Square, Jalan Coastal, 88100 Kota Kinabalu, Sabah" },
            new() { Name = "Suria Sabah",           State = "Sabah", Address = "Suria Sabah Shopping Mall, Jalan Tun Fuad Stephens, 88000 Kota Kinabalu, Sabah" },
            new() { Name = "VivaCity Kuching",      State = "Sarawak", Address = "VivaCity Megamall, Jalan Wan Alwi, 93350 Kuching, Sarawak" },
            new() { Name = "Bintang Megamall Miri", State = "Sarawak", Address = "Bintang Megamall, Jalan Miri-Pujut, 98000 Miri, Sarawak" },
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
    // Posters & banners for the sample movies (PIC: Erica Wong Xiao Yun)
    // Files:  wwwroot/posters/{title-slug}.jpg      (2:3, with title)
    //         wwwroot/movie-photos/{title-slug}.jpg (16:9, movie detail banner)
    // Runs ONCE: skipped as soon as any movie has a poster.
    // ------------------------------------------------------------------------
    private static void SeedMovieImages(DB db, string webRoot)
    {
        if (db.Movies.Any(m => m.PosterURL != null)) return;

        foreach (var m in db.Movies.Include(m => m.Photos).ToList())
        {
            // "Grandma's Garden" -> "grandmas-garden.jpg"
            var clean = m.Title.ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c == ' ').ToArray();
            var file = new string(clean).Replace(' ', '-') + ".jpg";

            if (File.Exists(Path.Combine(webRoot, "posters", file))) m.PosterURL = file;

            if (m.Photos.Count == 0 && File.Exists(Path.Combine(webRoot, "movie-photos", file)))
            {
                m.Photos.Add(new MoviePhoto { PhotoURL = file });
            }
        }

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
    // Demo batch: extra members + movies, then past & upcoming bookings
    // (PIC: Loong Qian Xing — bookings, payments & tickets for reports / charts)
    // Runs ONCE: skipped as soon as the database has any booking.
    // Bookings only use the sample members (memberN@cinema.com).
    // ------------------------------------------------------------------------
    private static void SeedDemoMembers(DB db, Helper hp)
    {
        var hash = hp.HashPassword(DefaultPassword);
        string[] names = ["Daniel Wong", "Farah Aziz", "Grace Ng", "Hafiz Rahman", "Irene Chong", "Kavitha Raj", "Marcus Teoh"];
        var existing = db.Users.Select(u => u.Email).ToHashSet();

        for (int i = 0; i < names.Length; i++)
        {
            var email = $"member{i + 4}@cinema.com";
            if (existing.Contains(email)) continue;
            db.Members.Add(new Member
            {
                Email = email,
                Name = names[i],
                Hash = hash,
                Phone = $"01244444{i + 10}",
                IsEmailVerified = true,
                CreatedAt = DateTime.Today.AddDays(-200 + i),
            });
        }
        db.SaveChanges();
    }

    private static void SeedDemoMovies(DB db)
    {
        var g = db.Genres.ToDictionary(x => x.Name, x => x.Id);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var existing = db.Movies.Select(m => m.Title).ToHashSet();

        void Add(string title, string genre, int minutes, string rating, string language, int releaseInDays, string status, string description)
        {
            if (existing.Contains(title) || !g.TryGetValue(genre, out var genreId)) return;
            db.Movies.Add(new Movie
            {
                Title = title, GenreId = genreId, DurationMinutes = minutes, Classification = rating, Language = language,
                ReleaseDate = today.AddDays(releaseInDays), Status = status, Description = description,
            });
        }

        Add("Nasi Lemak Heist",      "Comedy",    102, "P13", "Malay",     -12, MovieStatus.NowShowing, "Four hawker stall owners plan a daring theft to recover a stolen secret sambal recipe.");
        Add("Echoes of the Deep",    "Thriller",  116, "P13", "English",    -8, MovieStatus.NowShowing, "A salvage diver hears a distress call from a ship that sank forty years ago.");
        Add("Paper Lanterns",        "Romance",   109, "U",   "Mandarin",   -6, MovieStatus.NowShowing, "A lantern maker and a travelling photographer meet every Mid-Autumn Festival.");
        Add("Robo Recess",           "Animation",  92, "U",   "English",    10, MovieStatus.ComingSoon, "A shy student builds a robot best friend who turns the school upside down.");
        Add("Iron Monsoon",          "Action",    128, "18",  "English",    28, MovieStatus.ComingSoon, "A coast guard captain races a storm to stop a hijacked cargo ship.");
        Add("The Seventh Floor",     "Horror",    101, "18",  "Cantonese",  35, MovieStatus.ComingSoon, "The lift in an old apartment block keeps stopping at a floor that does not exist.");
        Add("Harimau Rising",        "Action",    121, "P13", "Malay",    -200, MovieStatus.Ended,      "A retired silat master returns to defend his hometown from a ruthless syndicate.");
        Add("Orbit Zero",            "Sci-Fi",    132, "P13", "English",  -160, MovieStatus.Ended,      "Stranded astronauts must rebuild their station before its orbit decays.");
        Add("Grandma's Garden",      "Drama",     106, "U",   "Mandarin", -125, MovieStatus.Ended,      "Three siblings reunite to save the garden their grandmother left behind.");
        db.SaveChanges();
    }

    private static void SeedDemoShowtimes(DB db, Random rnd)
    {
        var today = DateTime.Today;
        var now = DateTime.Now;
        var categories = db.SeatCategories.ToList();
        var halls = db.Halls.Where(h => h.Seats.Any()).OrderBy(h => h.Id).ToList();
        var movies = db.Movies.ToList();
        if (halls.Count == 0) return;

        var from = today.AddDays(-181);
        var busy = db.Showtimes.Where(s => s.StartTime >= from)
                               .Select(s => new { s.HallId, s.StartTime, s.EndTime }).AsEnumerable()
                               .Select(s => (s.HallId, s.StartTime, s.EndTime)).ToList();

        void Add(Movie movie, Hall hall, DateTime start, string status)
        {
            var end = start.AddMinutes(movie.DurationMinutes);
            // 15 minutes cleaning time, same rule as ShowtimeController
            if (busy.Any(b => b.HallId == hall.Id && b.StartTime < end.AddMinutes(15) && b.EndTime > start.AddMinutes(-15))) return;

            busy.Add((hall.Id, start, end));
            db.Showtimes.Add(new Showtime
            {
                MovieId = movie.Id, HallId = hall.Id, StartTime = start, EndTime = end, Status = status,
                Prices = categories.Select(c => new ShowtimePrice { SeatCategoryId = c.Id, Price = c.DefaultPrice }).ToList(),
            });
        }

        // Past 6 months (completed) -> monthly sales charts
        for (int d = -180; d <= -14; d += 2)
        {
            var day = today.AddDays(d);
            var date = DateOnly.FromDateTime(day);
            var showing = movies.Where(m => m.ReleaseDate <= date && m.Status != MovieStatus.ComingSoon &&
                                            (m.Status != MovieStatus.Ended || m.ReleaseDate.AddDays(75) >= date)).ToList();
            if (showing.Count == 0) continue;

            for (int n = 0; n < 2; n++)
            {
                Add(showing[rnd.Next(showing.Count)], halls[rnd.Next(halls.Count)], day.AddHours(n == 0 ? 14.5 : 20), ShowtimeStatus.Completed);
            }
        }

        // Morning shows for movies that have no upcoming showtime (the week's normal slots are taken)
        var withShows = db.Showtimes.Where(s => s.StartTime > now).Select(s => s.MovieId).Distinct().ToHashSet();
        var idle = movies.Where(m => m.Status == MovieStatus.NowShowing && m.DurationMinutes <= 120 && !withShows.Contains(m.Id)).ToList();
        for (int d = 1; d < 7 && idle.Count > 0; d++)
        {
            for (int h = 0; h < halls.Count; h++)
            {
                Add(idle[(h + d) % idle.Count], halls[h], today.AddDays(d).AddHours(8.75), ShowtimeStatus.Scheduled);
            }
        }

        db.SaveChanges();
    }

    private static void SeedDemoBookings(DB db, Random rnd)
    {
        var now = DateTime.Now;
        var recent = DateTime.Today.AddDays(-13);
        var emails = Enumerable.Range(1, 10).Select(i => $"member{i}@cinema.com").ToList();
        var members = db.Members.Where(m => emails.Contains(m.Email) && m.IsEmailVerified).OrderBy(m => m.Id).ToList();
        if (members.Count == 0) return;

        // All old showtimes + 60 recent + 60 upcoming. Showtimes with seats on hold are left alone.
        var free = db.Showtimes.Where(s => s.Status != ShowtimeStatus.Cancelled && !s.SeatHolds.Any())
                               .OrderBy(s => s.Id).Select(s => new { s.Id, s.StartTime, s.EndTime }).ToList();
        var mixed = free.OrderBy(_ => rnd.Next()).ToList();
        var ids = free.Where(s => s.StartTime < recent).Select(s => s.Id)
            .Concat(mixed.Where(s => s.StartTime >= recent && s.EndTime < now).Take(60).Select(s => s.Id))
            .Concat(mixed.Where(s => s.StartTime > now.AddHours(3)).Take(60).Select(s => s.Id)).ToList();

        var showtimes = db.Showtimes.Include(s => s.Prices).Where(s => ids.Contains(s.Id)).OrderBy(s => s.Id).ToList();
        var hallIds = showtimes.Select(s => s.HallId).Distinct().ToList();
        var seatsByHall = db.Seats.Where(s => hallIds.Contains(s.HallId) && s.IsActive)
                                  .OrderBy(s => s.Row).ThenBy(s => s.Number).AsEnumerable()
                                  .GroupBy(s => s.HallId).ToDictionary(x => x.Key, x => x.ToList());

        foreach (var show in showtimes)
        {
            var prices = show.Prices.ToDictionary(p => p.SeatCategoryId, p => p.Price);
            var rows = seatsByHall[show.HallId].Where(s => prices.ContainsKey(s.SeatCategoryId))
                                               .GroupBy(s => s.Row).OrderBy(_ => rnd.Next()).ToList();

            // 1-3 bookings per showtime, each in its own row (so seats never clash)
            foreach (var row in rows.Take(rnd.Next(1, 4)))
            {
                var seats = row.ToList();
                var count = Math.Min(rnd.Next(1, 5), seats.Count);
                var picked = seats.Skip(rnd.Next(seats.Count - count + 1)).Take(count).ToList();

                var past = show.EndTime < now;
                var latest = past ? show.StartTime : now;
                var paidAt = latest.AddMinutes(-rnd.Next(30, 60 * 72));
                var cancelled = rnd.Next(100) < 8;
                var total = picked.Sum(s => prices[s.SeatCategoryId]);

                db.Bookings.Add(new Booking
                {
                    MemberId = members[rnd.Next(members.Count)].Id,
                    ShowtimeId = show.Id,
                    BookingTime = paidAt.AddMinutes(-2),
                    PaidAt = paidAt,
                    CancelledAt = cancelled ? paidAt.AddMinutes(rnd.Next(5, 25)) : null,
                    Status = cancelled ? BookingStatus.Cancelled : BookingStatus.Paid,
                    TotalAmount = total,
                    // Cancellation is no-refund, so the payment stays Paid. No Stripe session (sample data).
                    Payment = new Payment { Amount = total, Status = BookingStatus.Paid },
                    Tickets = picked.Select(s => new Ticket
                    {
                        SeatId = s.Id,
                        Price = prices[s.SeatCategoryId],
                        QrCode = Guid.NewGuid(),
                        CheckedInAt = past && !cancelled && rnd.Next(100) < 90 ? show.StartTime.AddMinutes(-rnd.Next(5, 25)) : null,
                    }).ToList(),
                });
            }
        }

        db.SaveChanges();
    }
}
