using System;
using System.Collections.Generic;

namespace BookStorePOS.Database.AppDbContextModels;

public partial class TblSystemSetting
{
    public string SettingKey { get; set; } = null!;

    public bool SettingValue { get; set; }

    public string? Description { get; set; }

    public DateTime UpdatedAt { get; set; }
}
