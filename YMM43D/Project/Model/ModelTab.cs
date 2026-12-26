using System.ComponentModel.DataAnnotations;

namespace YMM43D.Project.Model
{
    public enum ModelTab
    {
        [Display(Name = "材質", Description = "モデルに入っている材質")]
        Materials,

        [Display(Name = "ボーン", Description = "モデルに入っているボーンの回転")]
        Bones,

        [Display(Name = "表情", Description = "モデルに入っている表情の強さ")]
        Faces,
    }
}
