using System.ComponentModel.DataAnnotations;

namespace YMM43D.Project.Items
{
    public enum CameraFovStyle
    {
        [Display(Name = "ズーム", Description = "狭くすると望遠、広くすると広角になります")]
        Angle,

        [Display(Name = "ドリーズーム", Description = "視野角に合わせてカメラを前後させ、見つめる点の写る大きさを保ちます")]
        Distance,
    }
}
