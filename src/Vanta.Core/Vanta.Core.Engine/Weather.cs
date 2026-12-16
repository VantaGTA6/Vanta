using System;
using System.Numerics;

namespace Vanta.Core.Engine;

public class Weather
{
	public Scene Scene;

	public Quaternion Orientation = Quaternion.Identity;

	public Quaternion OrientationInv = Quaternion.Identity;

	public float WindTime;

	public float WindAnimX;

	public float WindAnimY;

	public float WindAngle = 2f;

	public float WindStrength = 0.7f;

	public bool WindEnabled = true;

	public static Setting WindEnabledSetting = Settings.Register("Weather.EnableWind", SettingType.Bool, true);

	public Weather(Scene scene)
	{
		Scene = scene;
	}

	public void Update(float elapsed)
	{
		WindEnabled = WindEnabledSetting.GetBool();
		WindTime += elapsed;
		WindAngle += elapsed * 0.02f;
		if (WindAngle > (float)Math.PI * 2f)
		{
			WindAngle -= (float)Math.PI * 2f;
		}
		WindStrength = MathF.Sin(WindTime * 0.033333f) * 0.4f + 0.6f;
		float num = 0.5f + WindStrength * 0.5f;
		float num2 = MathF.Cos(WindAngle);
		float num3 = MathF.Sin(WindAngle);
		WindAnimX -= num2 * num * elapsed;
		WindAnimY -= num3 * num * elapsed;
	}
}
