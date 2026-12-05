using MedicalApi.Models;

namespace MedicalApi.Data;

// Исходные учебные данные добавляются миграцией один раз.
internal static class ClinicData
{
    public static SpravkaType[] SpravkaTypes =>
    [
        new() { Id = 1, Name = "Справка 083", Price = 100m, ValidDays = 30 },
        new() { Id = 2, Name = "Санитарная книжка", Price = 750m, ValidDays = 365 },
        new() { Id = 3, Name = "Справка в бассейн", Price = 200m, ValidDays = 180 },
        new() { Id = 4, Name = "Справка для спортсекции", Price = 250m, ValidDays = 180 }
    ];
}
