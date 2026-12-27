using System.ComponentModel.DataAnnotations;

namespace Bastilia.Rating.Domain;

public enum ProjectType
{
    [Display(Name = "Мастерение игры")]
    MasteringGame,
    [Display(Name = "Ролевой проект")]
    NearRpgProject,
    [Display(Name = "Командный выезд")]
    TeamPlaying,
    [Display(Name = "Внутрибастильский проект")]
    InternalProject,
    [Display(Name = "Мероприятие на конвенте")]
    ActivityOnConvent,
}

public enum BrandType
{
    [Display(Name = "Бастилия и друзья")]
    Bastilia,
    [Display(Name = "Поддерживаем проект")]
    PubliclySupported,
    [Display(Name = "Поддерживается частным образом")]
    PrivatelySupported,
    [Display(Name = "Просто отслеживаем")]
    JustTracked,
}

public enum BastiliaStatusType
{
    Member,
    President,
}

public enum ProjectLevel
{
    XS = 0, // ачивка = 1 балл
    S = 1, // ачивки = 3, 1 балл
    M = 2, // ачивки = 5, 3, 1 балл
    L = 3, // ачивки = 7, 4, 1 балл
}
