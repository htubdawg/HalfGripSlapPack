using System;
using System.Linq;
using HalfGripSlapPack;

internal static class WindshieldWeatherTests
{
	private static readonly PanePoint[] Opening = { new PanePoint(-1, 0), new PanePoint(1, 0), new PanePoint(0.85f, 0.9f), new PanePoint(-0.85f, 0.9f) };
	private static void Assert(bool pass, string message) { if (!pass) throw new Exception(message); }

	private static WindshieldWeatherState Simulate(WiperSpeed mode, float rain, float snow, float speed, int fps = 60, float duration = 20)
	{
		var field = new WindshieldWeatherState(Opening);
		var motor = new WiperState(); motor.SetSpeed(mode);
		var clock = new WindshieldWeatherClock();
		for (int i = 0; i < fps * duration; i++)
		{
			int steps = (int)Math.Ceiling(120f / fps);
			for (int s = 0; s < steps; s++)
			{
				float previous = motor.Sweep; motor.Tick(1f / fps / steps);
				clock.Record(1f / fps / steps, previous, motor.Sweep, false);
			}
			if (clock.TryStep(out float dt, out _, out float from, out float to))
			{
				field.Deposit(dt, rain, snow, speed, 0, 0, false);
				field.Wipe(from, to);
			}
		}
		return field;
	}

	private static float ClearedAreaMean(WindshieldWeatherState field)
	{
		var coverage = new WindshieldWeatherState(Opening);
		for (int i = 0; i < coverage.Water.Length; i++) coverage.Water[i] = 1;
		coverage.Wipe(0, 1);
		float sum = 0; int count = 0;
		for (int i = 0; i < field.Water.Length; i++)
			if (field.Inside[i] && coverage.Water[i] == 0) { sum += field.Water[i] + field.Snow[i]; count++; }
		return sum / count;
	}

	internal static void Run(Action<string, Action> check)
	{
		check("Cached field neighbors clamp at glass bounds without wrapping rows", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			var low = new WindshieldFieldStencil(new PanePoint(-100, -100), field);
			var high = new WindshieldFieldStencil(new PanePoint(100, 100), field);
			int width = WindshieldWeatherState.Width, last = field.Water.Length - 1;
			Assert(low.Center == 0 && low.Left == 0 && low.Down == 0 && low.Right == 1 && low.Up == width, "Lower bound wrapped.");
			Assert(high.Center == last && high.Right == last && high.Up == last && high.Left == last - 1 && high.Down == last - width, "Upper bound wrapped.");
			var edge = new WindshieldFieldStencil(new PanePoint(field.MinX, field.MinY + field.SpanY * 0.5f), field);
			Assert(edge.Left == edge.Center && edge.Right == edge.Center + 1 && edge.Up == edge.Center + width && edge.Down == edge.Center - width, "Side edge crossed a row.");
		});
		check("Dry weather leaves the windshield clear", () =>
		{
			var field = Simulate(WiperSpeed.Off, 0, 0, 50, duration: 1);
			Assert(field.Water.Sum() == 0 && field.Snow.Sum() == 0 && field.Impact.Sum() == 0 && field.Relief.Sum() == 0, "Dry weather deposited precipitation.");
		});
		check("Rain and snow impacts persist as separate buildup", () =>
		{
			var field = Simulate(WiperSpeed.Off, 0.3f, 0.7f, 0, duration: 2);
			Assert(field.Water.Sum() > 0 && field.Snow.Sum() > 0 && field.Impact.Sum() > 0, "Missing rain/snow or impact layer.");
			float before = field.Snow.Sum();
			field.Deposit(0.1f, 0, 0, 0, 0, 0, false);
			Assert(field.Snow.Sum() > before * 0.99f, "Snow disappeared when weather stopped.");
			field.Deposit(0.3f, 0, 0, 0, 0, 0, false);
			Assert(field.Impact.Sum() == 0 && field.Water.Sum() > 0, "Impact flash did not fade separately from buildup.");
		});
		check("Parked blades do not wipe; rubber clears both layers only inside its swept area", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			for (int i = 0; i < field.Water.Length; i++) if (field.Inside[i]) { field.Water[i] = 1; field.Snow[i] = 1; field.Relief[i] = 1; }
			float before = field.Water.Sum(); field.Wipe(0, 0);
			Assert(before == field.Water.Sum(), "Parked blades cleared glass.");
			field.Wipe(0, 0.5f);
			float half = field.Water.Sum();
			Assert(half < before && half > before * 0.5f, "Partial stroke over-cleared or did not clear.");
			field.Wipe(0.5f, 1);
			Assert(field.Water.Sum() < half && field.Water.Sum() > 0, "Full stroke must leave unswept edges.");
			Assert(field.Water.Sum() == field.Relief.Sum(), "Water or relief survived the blade mask.");
			// The passenger blade's top ridge may land on glass the driver blade already swept.
			int[] cleared = Enumerable.Range(0, field.Water.Length).Where(i => field.Inside[i] && field.Water[i] == 0).ToArray();
			Console.WriteLine("Swept pixels holding the other blade's ridge: " + cleared.Count(i => field.Snow[i] > 0) + " / " + cleared.Length);
			Assert(cleared.Count(i => field.Snow[i] > 0 || field.Slush[i] > 0) < cleared.Length * 0.05f, "Snow or slush survived under the blade.");
			Assert(field.Snow.Max() <= 1, "Plowed snow exceeded capacity.");
		});
		check("Blades plow snow into ridges where the stroke turns instead of deleting it", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			for (int i = 0; i < field.Water.Length; i++) if (field.Inside[i]) field.Snow[i] = 0.3f;
			var coverage = new WindshieldWeatherState(Opening);
			for (int i = 0; i < coverage.Water.Length; i++) coverage.Water[i] = 1;
			coverage.Wipe(0, 1);
			Func<int, bool> sweptPixel = i => field.Inside[i] && coverage.Water[i] == 0;
			float before = field.Snow.Sum();
			float plowed = Enumerable.Range(0, field.Snow.Length).Where(sweptPixel).Sum(i => field.Snow[i]);
			Func<float> bottom = () => Enumerable.Range(0, WindshieldWeatherState.Width * 12).Where(i => !sweptPixel(i)).Sum(i => field.Snow[i]);
			float bottomBefore = bottom();
			for (float s = 0; s < 1; s += 0.05f) field.Wipe(s, s + 0.05f);
			float bottomAfterUp = bottom();
			for (float s = 1; s > 0; s -= 0.05f) field.Wipe(s, Math.Max(0, s - 0.05f));
			Assert(Enumerable.Range(0, field.Snow.Length).Where(sweptPixel).All(i => field.Snow[i] == 0), "Swept glass kept snow.");
			Assert(field.Snow.Max() > 0.6f, "No ridge formed at the stroke ends.");
			Assert(field.Snow.Sum() > before - plowed + plowed * 0.2f, "The blades deleted the snow instead of plowing it.");
			Assert(bottomAfterUp < bottomBefore * 1.01f && bottom() > bottomBefore * 1.15f, "The down-stroke did not leave snow below the parked blades.");
			Console.WriteLine("Plowed snow kept in ridges after one full stroke: " + (field.Snow.Sum() - before + plowed) / plowed);
		});
		check("Snow that looks solid is always depth-masked; unmasked snow is only a faint dusting", () =>
		{
			var field = Simulate(WiperSpeed.Slow, 0.2f, 0.8f, 30, duration: 6);
			var triangles = new System.Collections.Generic.List<int>();
			field.PackedTriangles(triangles);
			var masked = new System.Collections.Generic.HashSet<int>();
			for (int t = 0; t < triangles.Count; t += 6)
			{
				int corner = triangles[t], row = corner / (WindshieldWeatherState.Width + 1);
				masked.Add(row * WindshieldWeatherState.Width + corner % (WindshieldWeatherState.Width + 1));
			}
			float worst = 0; int solid = 0;
			for (int k = 0; k < field.Snow.Length; k++)
			{
				if (!field.Inside[k]) continue;
				float cover = WindshieldWeatherOptics.Cover(field.Snow[k], field.Slush[k], WindshieldWeatherOptics.Threshold(k));
				if (cover >= 1) { solid++; Assert(masked.Contains(k), "A solid snow pixel was left out of the depth mask."); }
				else { Assert(!masked.Contains(k), "A see-through pixel was depth-masked."); worst = Math.Max(worst, cover); }
			}
			Assert(solid > 0 && worst <= 0.35f, "Unmasked snow is too opaque: " + worst);
			for (int k = 0; k < 1000; k++)
				Assert(WindshieldWeatherOptics.Threshold(k) >= 0.35f && WindshieldWeatherOptics.Threshold(k) <= 0.6f, "Packing threshold out of range.");
		});
		check("Defroster and rain melt snow into slush, which thaws into water", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			for (int i = 0; i < field.Snow.Length; i++) if (field.Inside[i]) field.Snow[i] = 1;
			for (int t = 0; t < 200; t++) field.Deposit(0.05f, 0, 0, 0, 0, 0, false);
			int w = WindshieldWeatherState.Width;
			float low = field.Snow[3 * w + w / 2], high = field.Snow[(WindshieldWeatherState.Height - 4) * w + w / 2];
			Assert(low < high * 0.85f && high > 0.9f, "The defroster did not melt the bottom of the glass first: " + low + " / " + high);
			Assert(field.Slush.Sum() > 0 && field.Water.Sum() > 0, "Melting snow made no slush or runoff.");
			var soaked = new WindshieldWeatherState(Opening);
			for (int i = 0; i < soaked.Water.Length; i++) if (soaked.Inside[i]) soaked.Water[i] = 1;
			for (int t = 0; t < 20; t++) soaked.Deposit(0.05f, 0, 1, 0, 0, 0, false);
			Assert(soaked.Slush.Sum() > soaked.Snow.Sum() * 3, "Snow landing on wet glass stayed powder.");
		});
		check("Packed snow and thick slush are fully opaque and depth-masked; water and thin slush are not", () =>
		{
			Assert(WindshieldWeatherOptics.Opacity(0, 0.8f) == 1 && WindshieldWeatherOptics.Packed(0.8f, 0), "Packed snow let the scene through.");
			Assert(WindshieldWeatherOptics.Opacity(0, 0, 1, 1) == 1 && WindshieldWeatherOptics.Packed(0, 1), "Thick slush let the scene through.");
			Assert(!WindshieldWeatherOptics.Packed(0, 0.4f) && WindshieldWeatherOptics.Opacity(0, 0, 1, 0.4f) < 0.25f, "Thin slush became opaque.");
			Assert(WindshieldWeatherOptics.Opacity(1, 0, 3) < 1 && !WindshieldWeatherOptics.Packed(0, 0), "Water became opaque or masked.");
			Assert(WindshieldWeatherOptics.Cover(0.2f) < WindshieldWeatherOptics.Cover(0.4f), "Snow cover does not grow with depth.");
			var field = new WindshieldWeatherState(Opening);
			var triangles = new System.Collections.Generic.List<int> { 7 };
			Assert(field.PackedTriangles(triangles) == 0 && triangles.Count == 0, "Clear glass produced a mask.");
			int packed = 0;
			for (int i = 0; i < field.Snow.Length; i += 3) if (field.Inside[i]) { field.Snow[i] = 1; packed++; }
			field.Slush[1] = 0.3f;
			Assert(field.PackedTriangles(triangles) == packed && triangles.Count == packed * 6, "Mask does not match the packed pixels.");
			int corners = (WindshieldWeatherState.Width + 1) * (WindshieldWeatherState.Height + 1);
			Assert(triangles.All(v => v >= 0 && v < corners), "Mask indexed outside the corner grid.");
		});
		check("Intensity and vehicle incidence increase deposition", () =>
		{
			var light = Simulate(WiperSpeed.Off, 0.2f, 0, 0, duration: 2);
			var heavy = Simulate(WiperSpeed.Off, 1, 0, 0, duration: 2);
			var moving = Simulate(WiperSpeed.Off, 1, 0, 50, duration: 2);
			Assert(heavy.Water.Sum() > light.Water.Sum() * 3, "Intensity has insufficient effect.");
			Assert(moving.Water.Sum() > heavy.Water.Sum() * 1.5f, "Car incidence did not add impacts.");
		});
		check("Relative airflow advects water in either direction while slush moves more slowly", () =>
		{
			foreach (float direction in new[] { -1f, 1f })
			{
				var field = new WindshieldWeatherState(Opening);
				int x = 80, y = 40, center = y * WindshieldWeatherState.Width + x;
				field.Water[center] = field.Snow[center] = field.Relief[center] = 1;
				float flow = direction * field.SpanX / WindshieldWeatherState.Width;
				field.Deposit(1, 0, 0, 0, flow, 0, false);
				Assert(field.Water[center + (int)direction] > 0.9f, "Water moved against airflow.");
				Assert(field.Snow[center] > 0.9f, "Slush moved as quickly as water.");
				Assert(field.Relief[center + (int)direction] > 0.8f, "Relief did not follow water runoff.");
			}
		});
		check("Continuous mode keeps vanilla precipitation clear and fast mode handles heavier rain", () =>
		{
			var off = Simulate(WiperSpeed.Off, 0.5f, 0, 0);
			var slow = Simulate(WiperSpeed.Slow, 0.5f, 0, 0);
			var normal = Simulate(WiperSpeed.Medium, 0.5f, 0, 0);
			var fast = Simulate(WiperSpeed.Fast, 1, 0, 0);
			float a = ClearedAreaMean(off), b = ClearedAreaMean(slow), c = ClearedAreaMean(normal), d = ClearedAreaMean(fast);
			Console.WriteLine("Buildup in swept area (vanilla off/intermittent/continuous; heavy fast): " + a + " / " + b + " / " + c + " / " + d);
			Assert(b < a * 0.3f && c < b, "Selected modes do not progressively reduce buildup.");
			Assert(WindshieldWeatherOptics.Opacity(c, 0) < 0.16f && WindshieldWeatherOptics.Opacity(d, 0) < 0.16f, "Continuous/fast failed visibility target.");
		});
		check("Washer deposits fluid in dry weather without inventing snow", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			field.Deposit(0.2f, 0, 0, 0, 0, 0, true);
			Assert(field.Water.Sum() > 0 && field.Snow.Sum() == 0 && field.Slush.Sum() == 0, "Washer fluid missing or snowy.");
		});
		check("Fast reduces average heavy-weather buildup compared with continuous", () =>
		{
			var coverage = new WindshieldWeatherState(Opening);
			for (int i = 0; i < coverage.Water.Length; i++) coverage.Water[i] = 1;
			coverage.Wipe(0, 1);
			int[] swept = Enumerable.Range(0, coverage.Water.Length).Where(i => coverage.Inside[i] && coverage.Water[i] == 0).ToArray();
			float[] averages = new float[2];
			for (int mode = 0; mode < 2; mode++)
			{
				var field = new WindshieldWeatherState(Opening);
				var motor = new WiperState(); motor.SetSpeed(mode == 0 ? WiperSpeed.Medium : WiperSpeed.Fast);
				for (int frame = 0; frame < 1200; frame++)
				{
					float previous = motor.Sweep; motor.Tick(1f / 60);
					field.Deposit(1f / 60, 0.6f, 0.4f, 35, 0, 0, false);
					field.Wipe(previous, motor.Sweep);
					if (frame >= 600 && frame % 6 == 0)
						averages[mode] += swept.Sum(i => field.Water[i] + field.Snow[i]) / swept.Length / 100;
				}
			}
			Assert(averages[1] < averages[0] * 0.8f, "Fast mode did not improve sustained heavy precipitation: " + averages[0] + " / " + averages[1]);
		});
		check("Frame rate changes preserve comparable buildup and clearing", () =>
		{
			float low = ClearedAreaMean(Simulate(WiperSpeed.Fast, 0.5f, 0.5f, 40, 30, 8));
			float high = ClearedAreaMean(Simulate(WiperSpeed.Fast, 0.5f, 0.5f, 40, 120, 8));
			Assert(Math.Abs(low - high) < 0.005f, "Buildup depends too strongly on frame rate: " + low + " vs " + high);
		});
		check("Invalid precipitation and airflow inputs cannot poison later simulation", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			field.Deposit(float.NaN, 1, 1, 0, 0, 0, false);
			field.Deposit(0.1f, float.NaN, float.PositiveInfinity, float.NaN, float.PositiveInfinity, float.NaN, false);
			field.Deposit(0.1f, 1, 0, 0, 0, 0, false);
			Assert(field.Water.Sum() > 0 && !float.IsNaN(field.Water.Sum()), "Invalid inputs broke subsequent deposits.");
		});
		check("Buildup stays finite, inside the opening and within capacity", () =>
		{
			var field = Simulate(WiperSpeed.Off, 1, 1, 100, duration: 3);
			for (int i = 0; i < field.Water.Length; i++)
			{
				Assert(field.Water[i] >= 0 && field.Water[i] <= 1 && field.Snow[i] >= 0 && field.Snow[i] <= 1 && field.Slush[i] >= 0 && field.Slush[i] <= 1 && field.Relief[i] >= 0 && field.Relief[i] <= 2, "Invalid field value.");
				Assert(field.Inside[i] || field.Water[i] + field.Snow[i] + field.Slush[i] + field.Relief[i] == 0, "Precipitation outside glass.");
			}
		});
		check("Weather field updates land on a fixed whole number of frames at about 40 per second", () =>
		{
			foreach (int fps in new[] { 30, 60, 75, 120, 144, 165, 240 })
			{
				var clock = new WindshieldWeatherClock(); int ticks = 0, last = -1;
				var gaps = new System.Collections.Generic.HashSet<int>();
				for (int i = 0; i < fps * 10; i++)
				{
					// Real frame times wobble a little; the stride must not.
					clock.Record(1f / fps * (1 + 0.08f * (float)Math.Sin(i * 1.7)), 0, 0, false);
					if (!clock.TryStep(out _, out _, out _, out _)) continue;
					ticks++;
					if (i > fps && last >= 0) gaps.Add(i - last);
					last = i;
				}
				float rate = ticks / 10f;
				Console.WriteLine("Field updates at " + fps + " FPS: every " + string.Join("/", gaps) + " frame(s), " + rate + " per second");
				Assert(gaps.Count == 1, "Uneven frame cadence at " + fps + " FPS: " + string.Join(",", gaps));
				Assert(rate >= 28 && rate <= 62, "Field rate out of range at " + fps + " FPS: " + rate);
			}
			var paused = new WindshieldWeatherClock();
			Assert(!paused.TryStep(out _, out _, out _, out _), "A frame with no time stepped the field.");
		});
		check("Batched clearing retains reversals, consumes each path once and preserves washer duration", () =>
		{
			var clock = new WindshieldWeatherClock();
			clock.Record(0.02f, 0.7f, 1, true);
			clock.Record(0.02f, 1, 0.9f, false);
			clock.Record(0.02f, 0.9f, 0.8f, false);
			Assert(clock.TryStep(out float dt, out float wash, out float from, out float to), "Field step was not due.");
			Assert(Math.Abs(dt - 0.06f) < 0.0001f && Math.Abs(wash - 1f / 3) < 0.0001f, "Washer duration changed.");
			Assert(from == 0.7f && to == 1, "Stroke reversal was missed.");
			clock.Record(0.02f, 0.4f, 0.6f, false); clock.Record(0.02f, 0.6f, 0.5f, false); clock.Record(0.02f, 0.5f, 0.45f, false);
			Assert(clock.TryStep(out _, out _, out float first, out float turn, out float last), "Directed step was not due.");
			Assert(first == 0.4f && turn == 0.6f && last == 0.45f, "Stroke direction was lost.");
			clock.Record(0.02f, 0.3f, 0.2f, false); clock.Record(0.02f, 0.2f, 0.5f, false); clock.Record(0.02f, 0.5f, 0.1f, false);
			Assert(clock.TryStep(out _, out _, out first, out turn, out last) && Math.Min(first, last) <= 0.1f && turn == 0.5f, "Several reversals lost part of the path.");
			Assert(!clock.TryStep(out _, out _, out _, out _), "Field step ran twice.");
			clock.Record(0.1f, 0, 0, false);
			Assert(clock.TryStep(out _, out _, out from, out to) && from == to, "Old wipe path was replayed while parked.");
			clock.Record(5, 0, 1, false);
			Assert(clock.TryStep(out dt, out _, out _, out _) && dt <= 0.25f, "Hitch created catch-up work.");
			Assert(!clock.TryStep(out _, out _, out _, out _), "Hitch left a catch-up queue.");
		});
		check("No-wiper rain develops substantial obscuration and the setting changes its strength", () =>
		{
			var field = Simulate(WiperSpeed.Off, 0.5f, 0, 0, 144, 10);
			float alpha = 0; int count = 0;
			for (int i = 0; i < field.Water.Length; i++)
				if (field.Inside[i]) { alpha += WindshieldWeatherOptics.Opacity(field.Water[i], 0); count++; }
			alpha /= count;
			Console.WriteLine("Vanilla rain, 10s with wipers off: mean opacity=" + alpha);
			Assert(alpha > 0.6f, "Wipers-off rain remained too transparent: " + alpha);
			Assert(WindshieldWeatherOptics.Opacity(0, 0) == 0, "Dry glass is obscured.");
			Assert(WindshieldWeatherOptics.Opacity(0.2f, 0, 2) > WindshieldWeatherOptics.Opacity(0.2f, 0, 1), "Obscuration setting has no effect.");
		});
		check("Headwind, tailwind and crosswind cannot keep a rainy windshield clear at racing speeds", () =>
		{
			float minimum = 1, maximum = 0;
			foreach (float speed in new[] { 40f, 80f, 120f })
				for (int heading = 0; heading < 8; heading++)
				{
					double angle = heading * Math.PI / 4;
					// Fixed 11-unit/s world wind, transformed into each car heading.
					// Representative tilted glass: normal=(0,.55,.835), up=(0,.835,-.55).
					float relativeForward = 11 * (float)Math.Cos(angle) - speed;
					float relativeSide = -11 * (float)Math.Sin(angle);
					float incidence = Math.Max(0, -relativeForward * 0.835f);
					float flowX = relativeSide * 0.0025f;
					float flowY = -0.018f * 0.835f - relativeForward * 0.55f * 0.0025f;
					var field = new WindshieldWeatherState(Opening);
					for (int tick = 0; tick < 200; tick++) field.Deposit(0.05f, 0.5f, 0, incidence, flowX, flowY, false);
					float opacity = 0; int count = 0;
					for (int k = 0; k < field.Water.Length; k++)
						if (field.Inside[k]) { opacity += WindshieldWeatherOptics.Opacity(field.Water[k], 0); count++; }
					opacity /= count;
					minimum = Math.Min(minimum, opacity); maximum = Math.Max(maximum, opacity);
					Assert(opacity > 0.6f, "Wind self-cleared rain at speed=" + speed + ", heading=" + heading + ": " + opacity);
				}
			Console.WriteLine("Racing-speed heading sweep, wipers off after 10s: mean opacity range=" + minimum + "–" + maximum);
		});
		check("Speed exposure cannot independently dry existing water", () =>
		{
			var stopped = new WindshieldWeatherState(Opening);
			var moving = new WindshieldWeatherState(Opening);
			int center = 40 * WindshieldWeatherState.Width + 80;
			stopped.Water[center] = moving.Water[center] = 0.8f;
			stopped.Deposit(0.2f, 0, 0, 0, 0, 0, false);
			moving.Deposit(0.2f, 0, 0, 120, 0, 0, false);
			Assert(stopped.Water.SequenceEqual(moving.Water), "Speed still acts as a separate dryer.");
		});
		check("Refraction copies are gated by visible wet samples, not whole-glass mean", () =>
		{
			Assert(WindshieldRefractionMath.Visible(0.1f, 0.2f, -0.2f, 1, 0.1f), "Visible wet glass was rejected.");
			Assert(!WindshieldRefractionMath.Visible(0, 0, 0, 1, 0.1f), "Dry glass requested a copy.");
			Assert(!WindshieldRefractionMath.Visible(1, 2, 0, 1, 0.1f), "Off-screen water requested a copy.");
			Assert(!WindshieldRefractionMath.Visible(1, 0, 0, -1, 0.1f), "Water behind the camera requested a copy.");
		});
		check("Refraction follows field gradients and impacts without independently animated waves", () =>
		{
			PanePoint dry = WindshieldRefractionMath.Offset(0, 1, 1, 1, 1, 0.008f);
			Assert(dry.X == 0 && dry.Y == 0, "Cleared glass still distorts.");
			PanePoint still = WindshieldRefractionMath.Offset(1, 0, 0, 0, 0, 0.008f);
			Assert(still.X == 0 && still.Y == 0, "Unchanging water invented an animated wave.");
			PanePoint full = WindshieldRefractionMath.Offset(1, 0, 0, 1, -1, 0.008f);
			Assert(full.X > 0 && full.Y < 0, "Saturated glass flattened into a tint.");
			PanePoint bounded = WindshieldRefractionMath.Offset(1, 100, -100, 1, 1, 0.02f);
			Assert(Math.Abs(bounded.X) <= 0.02f && Math.Abs(bounded.Y) <= 0.02f, "Distortion escaped its sampling bound.");
		});
		check("Low-resolution capture preserves viewport aspect", () =>
		{
			Assert(WindshieldRefractionMath.CopyHeight(640, 16f / 9) == 360, "16:9 capture has wrong height.");
			Assert(WindshieldRefractionMath.CopyHeight(640, 4f / 3) == 480, "4:3 capture has wrong height.");
			Assert(WindshieldRefractionMath.CopyHeight(320, 1000) == 64, "Capture height lost its lower bound.");
		});
		check("Render-graph origin conversion handles both texture orientations automatically", () =>
		{
			WindshieldRefractionMath.BlitScale(0.8f, 0.6f, false, out float x, out float y, out float offset);
			Assert(x == 0.8f && y == 0.6f && offset == 0, "Same-origin blit changed orientation.");
			WindshieldRefractionMath.BlitScale(0.8f, 0.6f, true, out x, out y, out offset);
			Assert(x == 0.8f && y == -0.6f && offset == 0.6f, "Cross-origin blit failed to flip/offset.");
		});
		check("Refraction keeps a strong tint floor and does not dilute snow", () =>
		{
			foreach (float water in new[] { 0.05f, 0.5f, 1f })
				Assert(WindshieldWeatherOptics.RefractionFloor(water, 0) >= WindshieldWeatherOptics.Opacity(water, 0) * 0.499f, "Refraction removed the visibility floor.");
			Assert(WindshieldWeatherOptics.RefractionFloor(0, 1) >= 0.94f, "Refraction diluted snow opacity.");
		});
		check("Field revision invalidates optics after simulation and clearing", () =>
		{
			var field = new WindshieldWeatherState(Opening); uint initial = field.Revision;
			field.Deposit(0.05f, 0.5f, 0, 0, 0, 0, false);
			Assert(field.Revision != initial, "Deposition did not update optics.");
			initial = field.Revision; field.Wipe(0, 0.5f);
			Assert(field.Revision != initial, "Wiping did not update optics.");
			initial = field.Revision; field.Deposit(0, 1, 1, 0, 0, 0, false); field.Wipe(0, 0);
			Assert(field.Revision == initial, "No-op step invalidated optics.");
		});
		check("Droplet relief survives water saturation and the short impact flash", () =>
		{
			var field = new WindshieldWeatherState(Opening);
			for (int k = 0; k < field.Water.Length; k++) if (field.Inside[k]) field.Water[k] = 1;
			for (int i = 0; i < 10; i++) field.Deposit(0.05f, 1, 0, 0, 0, 0, false);
			field.Deposit(0.4f, 0, 0, 0, 0, 0, false);
			Assert(field.Impact.Sum() == 0 && field.Relief.Sum() > 0, "Relief disappeared with the flash.");
			int shifted = 0;
			for (int y = 1; y < WindshieldWeatherState.Height - 1; y++)
				for (int x = 1; x < WindshieldWeatherState.Width - 1; x++)
				{
					int k = y * WindshieldWeatherState.Width + x;
					if (!field.Inside[k]) continue;
					var offset = WindshieldRefractionMath.Offset(field.Water[k], 2 * (field.Relief[k - 1] - field.Relief[k + 1]),
						2 * (field.Relief[k - WindshieldWeatherState.Width] - field.Relief[k + WindshieldWeatherState.Width]), 0, 0, 0.008f);
					if (WindshieldRefractionMath.PointOffset(offset.X, 320) != 0 || WindshieldRefractionMath.PointOffset(offset.Y, 180) != 0) shifted++;
				}
			Assert(shifted > 50, "Saturated water had no point-visible droplet detail: " + shifted);
			Console.WriteLine("Saturated glass with flash faded: " + shifted + " field samples retain whole-texel distortion.");
		});
		check("Point filtering keeps meaningful offsets and rejects tiny noise", () =>
		{
			float positive = WindshieldRefractionMath.PointOffset(0.0006f, 320);
			float negative = WindshieldRefractionMath.PointOffset(-0.0006f, 320);
			Assert(Math.Abs(positive * 320 - 1) < 0.0001f && negative == -positive, "Subtexel displacement was rounded away or reversed.");
			Assert(WindshieldRefractionMath.PointOffset(0, 320) == 0 && WindshieldRefractionMath.PointOffset(0.00001f, 320) == 0, "Numerical noise created displacement.");
			Assert(Math.Abs(WindshieldRefractionMath.PointOffset(1, 180)) <= 0.02f, "Quantization exceeded its bound.");
		});
	}
}
