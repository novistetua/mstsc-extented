namespace RdpClientPro.Models
{
    public enum EndpointSelectionMode
    {
        /// <summary>Всегда спрашивать пользователя, какой адрес использовать.</summary>
        Manual = 0,

        /// <summary>Использовать адрес, помеченный как IsDefault (либо первый по Priority).</summary>
        FixedDefault = 1,

        /// <summary>Перебрать адреса по Priority и подключиться к первому, который отвечает на порт (TCP-пинг).</summary>
        AutoFirstAvailable = 2,

        /// <summary>Проверить все адреса параллельно и выбрать тот, что ответил быстрее всех.</summary>
        AutoFastest = 3,
    }
}
