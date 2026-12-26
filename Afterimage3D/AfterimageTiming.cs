using System.ComponentModel.DataAnnotations;

namespace Afterimage3D
{
    public enum AfterimageTiming
    {
        [Display(Name = "生成時の値", Description = "残像ができた時点の値がそのまま残ります")]
        Moment,

        [Display(Name = "経過時間", Description = "いちばん新しい残像が始まりの値、いちばん古い残像が終わりの値になります")]
        Age,
    }
}
