using System.ComponentModel.DataAnnotations;

namespace YMM43D.Project.Model
{
    public enum ModelSlotBlend
    {
        [Display(Name = "モデル設定", Description = "モデルに書かれた透け方を使います")]
        Model,

        [Display(Name = "不透明", Description = "透けさせずに塗ります")]
        Opaque,

        [Display(Name = "切り抜き", Description = "薄いところを切り抜きます")]
        Mask,

        [Display(Name = "半透明", Description = "薄いところを半透明で重ねます")]
        Blend,
    }
}
