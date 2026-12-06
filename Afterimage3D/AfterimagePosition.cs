using System.ComponentModel.DataAnnotations;

namespace Afterimage3D
{
    public enum AfterimagePosition
    {
        [Display(Name = "手前", Description = "残像を本体の手前に重ねます")]
        Front,

        [Display(Name = "後ろ", Description = "残像を本体の後ろに重ねます")]
        Back,

        [Display(Name = "残像のみ", Description = "本体を描かずに残像だけを描きます")]
        AfterimageOnly,
    }
}
