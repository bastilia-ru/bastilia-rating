using System.Text;
using Bastilia.Rating.Database.Entities;
using Bastilia.Rating.Domain;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.EntityFrameworkCore;
using AchievementTemplate = Bastilia.Rating.Database.Entities.AchievementTemplate;
using BastiliaProject = Bastilia.Rating.Database.Entities.BastiliaProject;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>
/// Данные портала. Все люди, проекты и игры вымышлены: снимки экрана публикуются.
/// Даты постоянные, а всё, что должно быть «сейчас активно», заканчивается в 2099 году. Если портал отсчитывает срок
/// от сегодняшнего дня, дата тоже из 2099 года: иначе однажды тест упадёт сам собой.
/// </summary>
internal static class SeedData
{
    public const int SiteAdminId = 1;
    public const int PresidentId = 2;
    public const int CoordinatorId = 3;
    public const int MemberId = 4;

    private static readonly DateOnly FarFuture = new(2099, 12, 31);

    public static async Task Fill(AppDbContext context)
    {
        var strazh = CreateUser(SiteAdminId, "Страж Ворот", "СВ", "strazh", new(1985, 3, 14), memberSince: new(2012, 5, 1), telegram: "example_strazh");
        var agata = CreateUser(PresidentId, "Агата Винтер", "АВ", "agata", new(1988, 12, 5), memberSince: new(2014, 2, 10), telegram: "example_agata");
        AddStatus(agata, BastiliaStatusType.President, new(2019, 6, 2), new(2020, 6, 1));
        AddStatus(agata, BastiliaStatusType.President, new(2026, 6, 2), FarFuture);
        var tihon = CreateUser(CoordinatorId, "Тихон Лесной", "ТЛ", "tihon", new(1990, 6, 21), memberSince: new(2016, 9, 1));
        var marta = CreateUser(MemberId, "Марта Ковальски", "МК", "marta", new(1992, 9, 17), memberSince: new(2018, 3, 15));
        // Не участвует в рейтинге
        var iskra = CreateUser(5, "Искра Полынь", "ИП", "iskra", memberSince: new(2017, 11, 20));
        iskra.ParticipateInRating = false;
        // Бывший бастилец
        var gektor = CreateUser(6, "Гектор Старый", "ГС", birthDay: new(1979, 1, 30));
        AddStatus(gektor, BastiliaStatusType.Member, new(2005, 4, 1), new(2015, 10, 1));
        // Прибастиленный: ачивки есть, членства не было
        var luka = CreateUser(7, "Лука Перекатный", "ЛП", "luka");
        // Все ачивки истекли
        var olga = CreateUser(8, "Ольга Флюгер", "ОФ");
        var konstantin = CreateUser(9, "Константин-Аврелий Верхнекамнегорский-Заозёрный", "КА", birthDay: new(1983, 11, 2), memberSince: new(2020, 1, 12));
        // Бастилец без ачивок
        var nikodim = CreateUser(10, "Никодим Пустой", "НП", "nikodim", memberSince: new(2025, 8, 30));
        var vera = CreateUser(11, "Вера Ключница", "ВК", "vera", new(1987, 7, 11), memberSince: new(2013, 7, 7));
        // Ушёл и вернулся
        var pavel = CreateUser(12, "Павел Шорох", "ПШ", "shoroh", new(1994, 2, 8), memberSince: new(2021, 5, 5));
        AddStatus(pavel, BastiliaStatusType.Member, new(2015, 1, 1), new(2018, 12, 31));

        // Завершён, все ссылки и поля заполнены
        var brod = CreateProject(1, "Осада Чёрного Брода", "chernyi-brod", "ЧБ", ProjectType.MasteringGame, BrandType.Bastilia,
            start: new(2025, 7, 17), end: new(2025, 7, 20), coordinators: [agata, tihon]);
        brod.ProjectDescription = "Большая полевая игра о последней пограничной крепости: три лагеря, рыночный посад и осада с настоящим тараном.";
        brod.ProjectLevel = ProjectLevel.L;
        brod.ProjectOfTheYear = true;
        brod.JoinrpgProjectId = 990001;
        brod.KogdaIgraProjectId = 990101;
        brod.ProjectUri = "https://example.org/brod";
        AddCoordinator(brod, gektor, removed: new(2025, 1, 1));

        // Завершён, шаблонов ачивок нет
        var fonar = CreateProject(2, "Фонарный переулок", "fonar", "ФП", ProjectType.NearRpgProject, BrandType.PubliclySupported,
            start: new(2024, 10, 5), end: new(2024, 10, 6), coordinators: [iskra]);
        fonar.ProjectDescription = "Городская игра на одну ночь. Ачивки ещё не заведены.";
        fonar.ProjectLevel = ProjectLevel.M;

        // Завершён, уровня и адреса (slug) нет, ачивки никому не выданы
        var depo = CreateProject(3, "Бал в старом депо", null, "БД", ProjectType.InternalProject, BrandType.Bastilia,
            start: new(2023, 11, 11), end: new(2023, 11, 11), coordinators: [tihon]);

        // Постоянный: новости всех видов, нужна помощь
        var shkola = CreateProject(4, "Летняя школа мастеров", "letnyaya-shkola", "ЛШ", ProjectType.InternalProject, BrandType.Bastilia,
            start: new(2022, 4, 1), end: null, coordinators: [tihon]);
        shkola.OngoingProject = true;
        shkola.ProjectDescription = "Постоянный проект: лекции, разборы и мастерские для начинающих мастеров.";
        shkola.HowToHelp = "Нужны лекторы по логистике и человек, который напечатает методички.";
        shkola.NewsCadence = NewsCadence.Yearly;

        // Постоянный, новостей давно не было
        var vestnik = CreateProject(5, "Вестник крепости", "vestnik", "ВК", ProjectType.NearRpgProject, BrandType.PubliclySupported,
            start: new(2021, 1, 10), end: null, coordinators: [tihon, iskra]);
        vestnik.OngoingProject = true;
        vestnik.HowToHelp = "Ищем иллюстратора.";

        // Будущий, без ачивок и новостей
        var solveig = CreateProject(6, "Дорога на Сольвейг", "solveig", "ДС", ProjectType.TeamPlaying, BrandType.Bastilia,
            start: new(2098, 8, 10), end: null, coordinators: [agata]);
        solveig.PlannedEndDate = new(2098, 8, 15);

        // Уже прошёл, но завершение не отмечено
        var turnir = CreateProject(7, "Зимний турнир фехтовальщиков", "turnir", "ЗТ", ProjectType.ActivityOnConvent, BrandType.PrivatelySupported,
            start: new(2026, 11, 28), end: null, coordinators: [tihon]);
        turnir.PlannedEndDate = new(2026, 11, 29);

        var maskarad = CreateProject(8, "Отменённый маскарад", "maskarad", "ОМ", ProjectType.NearRpgProject, BrandType.Bastilia,
            start: new(2025, 9, 1), end: null, coordinators: [marta]);
        maskarad.DeletedAt = Utc(2025, 6, 1);

        // Завершён, координаторов нет, все ачивки истекли
        var mayak = CreateProject(9, "Ярмарка у маяка", "mayak", "ЯМ", ProjectType.ActivityOnConvent, BrandType.JustTracked,
            start: new(2022, 9, 3), end: new(2022, 9, 4), coordinators: []);
        mayak.ProjectLevel = ProjectLevel.XS;

        var val = CreateProject(10, "Экспедиция «Девятый вал»", "devyatyi-val", "9В", ProjectType.TeamPlaying, BrandType.PrivatelySupported,
            start: new(2024, 5, 1), end: new(2024, 5, 5), coordinators: [vera]);
        val.ProjectLevel = ProjectLevel.S;

        var longName = CreateProject(11, "Большая историческая реконструкция торгового города Верхнекамнегорска накануне весеннего половодья", null, "ВГ",
            ProjectType.MasteringGame, BrandType.Bastilia, start: new(2098, 4, 20), end: null, coordinators: [marta, pavel]);
        longName.HowToHelp = "Нужны руки: строить мост, ворота, причал и колокольню, а ещё возить доски со склада на полигон в апреле и мае.";

        var komendant = CreateTemplate(brod, agata, "Комендант Чёрного Брода", "Главный мастер игры «Осада Чёрного Брода».", 7);
        var osada = CreateTemplate(brod, agata, "Мастер осадного дела", "Отвечал за таран, стены и безопасность штурма.", 4);
        var zaschitnik = CreateTemplate(brod, agata, "Защитник брода", "Помогал на полигоне.", 1);
        var rasporyaditel = CreateTemplate(depo, tihon, "Распорядитель бала", "Вёл бал и следил за паровозом.", 3);
        var nastavnik = CreateTemplate(shkola, tihon, "Наставник школы", "Прочитал не меньше трёх лекций за год.", 3, yearly: true);
        var slushatel = CreateTemplate(shkola, tihon, "Слушатель школы", "Был на всех занятиях сезона.", 1, yearly: true);
        var metodist = CreateTemplate(shkola, tihon, "Методист", "Пока никому не выдана: шаблон можно удалить.", 1);
        var smotritel = CreateTemplate(mayak, vera, "Смотритель маяка", "Дежурил на ярмарке всю ночь.", 1);
        var kapitan = CreateTemplate(val, vera, "Капитан «Девятого вала»", "Собрал и довёз команду.", 3);
        var matros = CreateTemplate(val, vera, "Матрос «Девятого вала»", "Ездил с командой.", 1);

        var removed = Grant(zaschitnik, pavel, agata, new(2025, 7, 25));
        removed.RemovedByUser = tihon;
        removed.RemovedDate = new(2025, 9, 1);
        Grant(zaschitnik, luka, agata, new(2025, 7, 25), FarFuture).OverrideName = "Проводник через брод";

        context.AddRange(strazh, agata, tihon, marta, iskra, gektor, luka, olga, konstantin, nikodim, vera, pavel);
        context.AddRange(brod, fonar, depo, shkola, vestnik, solveig, turnir, maskarad, mayak, val, longName);
        context.AddRange(rasporyaditel, metodist);
        context.AddRange(
            removed,
            Grant(komendant, agata, strazh, new(2025, 7, 25), FarFuture),
            Grant(osada, tihon, agata, new(2025, 7, 25), FarFuture),
            Grant(osada, vera, agata, new(2025, 7, 25)),
            Grant(zaschitnik, marta, agata, new(2025, 7, 25), FarFuture),
            Grant(zaschitnik, iskra, agata, new(2025, 7, 25)),
            Grant(zaschitnik, konstantin, agata, new(2025, 7, 25), expires: new(2026, 7, 25)),
            Grant(zaschitnik, olga, agata, new(2025, 7, 25), expires: new(2026, 7, 25)),
            Grant(nastavnik, tihon, agata, new(2026, 6, 10), FarFuture),
            Grant(nastavnik, marta, tihon, new(2025, 6, 10), expires: new(2026, 6, 10)),
            Grant(slushatel, marta, tihon, new(2026, 6, 10)),
            Grant(slushatel, strazh, tihon, new(2026, 6, 10)),
            Grant(slushatel, agata, tihon, new(2026, 6, 10)),
            Grant(smotritel, vera, vera, new(2022, 9, 5), expires: new(2023, 9, 5)),
            Grant(smotritel, gektor, vera, new(2022, 9, 5), expires: new(2023, 9, 5)),
            Grant(kapitan, vera, agata, new(2024, 5, 6)),
            Grant(matros, marta, vera, new(2024, 5, 6)),
            Grant(matros, konstantin, vera, new(2024, 5, 6)),
            Grant(matros, pavel, vera, new(2024, 5, 6)),
            // В списке /admin/users/telegram только те, кому ачивку выдали за последний год
            Grant(matros, strazh, vera, FarFuture),
            Grant(matros, agata, vera, FarFuture));
        context.AddRange(
            CreateNews(shkola, tihon, Utc(2026, 12, 20), NewsSendStatus.Sent, """
                # Открыт набор на весну

                Программа готова. **Главное:**

                - лекции по субботам;
                - мастерская *по бумагам и допускам*;
                - разбор сданных вводных.

                Прочитать [правила школы](https://example.org/shkola/rules) и написать координатору.
                """),
            CreateNews(shkola, agata, Utc(2026, 12, 10), NewsSendStatus.Failed, "Методички ушли в печать, раздадим в январе.", "Bad Request: chat not found"),
            CreateNews(shkola, tihon, Utc(2026, 11, 28), NewsSendStatus.NotSent, "Заметка сохранена, но в Telegram не отправлялась."),
            CreateNews(vestnik, iskra, Utc(2026, 8, 3), NewsSendStatus.Sent, "Вышел летний номер стенгазеты."),
            CreateNews(brod, agata, Utc(2025, 7, 22), NewsSendStatus.Sent, "Игра прошла! Спасибо всем, кто строил и штурмовал."));
        context.AddRange(
            new ClubEvent { EventType = BastiliaCalendarItemType.BirthdayParty, EventDate = new(2026, 7, 10), Length = 3, User = vera },
            new ClubEvent { EventType = BastiliaCalendarItemType.ProjectGathering, EventDate = new(2026, 4, 18), Length = 2, Project = shkola, Title = "Сбор лекторов школы" },
            new ClubEvent { EventType = BastiliaCalendarItemType.BastiliaDinner, EventDate = new(2026, 2, 14), Title = "Зимний ужин в крепости" },
            new ClubEvent { EventType = BastiliaCalendarItemType.PartyEvent, EventDate = new(2026, 12, 31), Length = 2, Title = "Новогодняя вечеринка" });
        context.AddRange(
            new KogdaIgraGame { KogdaIgraGameId = 990201, Name = "Тени над Вересковой пустошью", StartDate = new(2026, 8, 13), EndDate = new(2026, 8, 16), LastUpdatedAt = Utc(2026, 1, 1) },
            new KogdaIgraGame { KogdaIgraGameId = 990202, Name = "Последний дилижанс", StartDate = new(2026, 6, 5), EndDate = new(2026, 6, 5), LastUpdatedAt = Utc(2026, 1, 1) });

        await context.SaveChangesAsync();

        // Id проектов заданы явно, последовательность о них не знает
        await context.Database.ExecuteSqlRawAsync("""SELECT setval(pg_get_serial_sequence('"BastiliaProjects"', 'BastiliaProjectId'), 100)""");
    }

    /// <summary>Картинка с подписью вместо внешних аватаров и логотипов.</summary>
    public static string CreatePicture(string label, string color)
        => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes($"""
            <svg xmlns="http://www.w3.org/2000/svg" width="150" height="150"><rect width="150" height="150" fill="{color}"/>
            <text x="75" y="95" font-family="sans-serif" font-size="56" fill="#fff" text-anchor="middle">{label}</text></svg>
            """));

    private static User CreateUser(int id, string name, string initials, string? slug = null, DateOnly? birthDay = null, DateOnly? memberSince = null, string? telegram = null)
    {
        var user = new User
        {
            JoinRpgUserId = new UserIdentification(id),
            Username = name,
            AvatarUrl = CreatePicture(initials, "#7a5195"),
            ParticipateInRating = true,
            Slug = slug,
            BirthDay = birthDay,
            TelegramChatId = telegram is null ? null : 100_000_000 + id,
            TelegramUsername = telegram,
        };
        if (memberSince is DateOnly since)
        {
            AddStatus(user, BastiliaStatusType.Member, since, null);
        }
        return user;
    }

    private static void AddStatus(User user, BastiliaStatusType status, DateOnly begin, DateOnly? end)
        => user.BastiliaStatuses.Add(new UsersBastiliaStatus { JoinrpgUserId = user.JoinRpgUserId, User = user, StatusType = status, BeginDate = begin, EndDate = end });

    private static BastiliaProject CreateProject(int id, string name, string? slug, string initials, ProjectType type, BrandType brand,
        DateOnly start, DateOnly? end, User[] coordinators)
    {
        var project = new BastiliaProject
        {
            BastiliaProjectId = new BastiliaProjectId(id),
            ProjectName = name,
            Slug = slug,
            ProjectIconUri = CreatePicture(initials, "#2f6f4f"),
            ProjectType = type,
            BrandType = brand,
            CreateDate = start.AddMonths(-6),
            PlannedStartDate = start,
            StartDate = start,
            PlannedEndDate = end,
            EndDate = end,
        };
        foreach (var coordinator in coordinators)
        {
            AddCoordinator(project, coordinator);
        }
        return project;
    }

    private static void AddCoordinator(BastiliaProject project, User user, DateOnly? removed = null)
        => project.ProjectAdmins.Add(new ProjectAdmin { Project = project, User = user, AddDate = project.CreateDate, RemoveDate = removed });

    private static AchievementTemplate CreateTemplate(BastiliaProject project, User owner, string name, string description, int rating, bool yearly = false)
        => new()
        {
            Project = project,
            Owner = owner,
            AchievementName = name,
            AchievementDescription = description,
            AchievementImageUrl = CreatePicture(rating.ToString(), "#8b2f2f"),
            AchievementRatingValue = rating,
            YearlyAchievement = yearly,
            CreateDate = Utc(2025, 1, 1).UtcDateTime,
        };

    private static Achievement Grant(AchievementTemplate template, User user, User grantedBy, DateOnly date, DateOnly? expires = null)
    {
        // Id ссылок проставит EF по навигациям
        var achievement = new Achievement
        {
            AchievementTemplateId = null!,
            UserId = null!,
            GrantedBy = null!,
            Template = template,
            User = user,
            GrantedByUser = grantedBy,
            RemovedByUser = null,
            GrantedDate = date,
            ExpirationDate = expires,
        };
        template.Achievements.Add(achievement);
        return achievement;
    }

    private static ProjectNewsEntity CreateNews(BastiliaProject project, User author, DateTimeOffset createdAt, NewsSendStatus status, string text, string? error = null)
        => new() { Project = project, Author = author, CreatedAt = createdAt, SendStatus = status, Text = text, TelegramError = error };

    private static DateTimeOffset Utc(int year, int month, int day) => new(year, month, day, 12, 0, 0, TimeSpan.Zero);
}
