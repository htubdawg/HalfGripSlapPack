using System;

namespace HalfGripSlapPack
{
	// Motor samples are cheap. Accumulate their actual traversed range without
	// touching the field, then perform one field pass/upload at most 20 times/sec.
	/// <summary>Batches deposition and sampled blade paths into at most twenty field updates per second.</summary>
	internal sealed class WindshieldWeatherClock
	{
		internal const double Interval = 1.0 / 20;
		private double clock, elapsed, washing;
		private float low = 1, high;
		private float start = float.NaN, end;
		private bool firstRising, lastRising;
		private int reversals;

		internal void Record(float seconds, float previous, float current, bool washer)
		{
			if (!(seconds > 0) || float.IsInfinity(seconds)) return;
			clock += seconds; elapsed += seconds;
			if (washer) washing += seconds;
			if (Math.Abs(current - previous) < 0.000001f) return;
			low = Math.Min(low, Math.Min(previous, current));
			high = Math.Max(high, Math.Max(previous, current));
			bool rising = current > previous;
			if (float.IsNaN(start)) { start = previous; firstRising = lastRising = rising; }
			else if (rising != lastRising) { reversals++; lastRising = rising; }
			end = current;
		}

		internal bool TryStep(out float seconds, out float washerFraction, out float from, out float to)
		{
			bool due = TryStep(out seconds, out washerFraction, out float first, out float turn, out float last);
			from = Math.Min(first, Math.Min(turn, last)); to = Math.Max(first, Math.Max(turn, last));
			return due;
		}

		/// <summary>
		/// Like the range form, but keeps the blade's direction: it moved from <paramref name="first"/> to
		/// <paramref name="turn"/> and then back to <paramref name="last"/>. A stroke lasts far longer than
		/// one step, so a step holds at most one reversal. All three are equal while parked.
		/// </summary>
		internal bool TryStep(out float seconds, out float washerFraction, out float first, out float turn, out float last)
		{
			seconds = washerFraction = first = turn = last = 0;
			if (clock < Interval) return false;
			clock = Math.Max(0, clock % Interval);
			// No catch-up loop after a hitch. Bound weather work and discard excess
			// weather time, while the motor still advances through the complete frame.
			seconds = (float)Math.Min(elapsed, 0.25);
			washerFraction = (float)(washing / elapsed);
			if (high > low)
			{
				first = start; last = end;
				turn = firstRising ? high : low;
				// Only a hitch packs several reversals into one step: cover the whole range.
				if (reversals > 1) { first = low; turn = high; }
			}
			elapsed = washing = 0; low = 1; high = 0; start = float.NaN; reversals = 0;
			return true;
		}
	}

	internal static class WindshieldWeatherOptics
	{
		/// <summary>Cover at or above which snow/slush is packed: drawn fully opaque and written into the camera depth.</summary>
		internal const float PackedCover = 0.9f;

		/// <summary>
		/// Visual cover of the frozen layers. Snow covers quickly and packs solid; slush stays
		/// translucent until it is a thick clump. Packed cover is exactly 1, so nothing behind it shows.
		/// </summary>
		internal static float Cover(float snow, float slush = 0)
		{
			float cover = 1 - (1 - WindshieldWeatherState.Unit(snow * 1.4f)) * (1 - WindshieldWeatherState.Unit(slush) * 0.9f);
			return cover >= PackedCover ? 1 : cover;
		}

		/// <summary>True where the frozen layers fully hide the scene behind the glass.</summary>
		internal static bool Packed(float snow, float slush) => Cover(snow, slush) >= 1;

		/// <summary>Keeps at least half of water obscuration while retaining full snow/slush cover.</summary>
		internal static float RefractionFloor(float water, float snow, float strength = 1, float slush = 0) =>
			1 - (1 - Opacity(water, 0, strength) * 0.5f) * (1 - Cover(snow, slush));

		internal static float Opacity(float water, float snow, float strength = 1, float slush = 0)
		{
			float film = WindshieldWeatherState.Unit(water) * 5 * strength;
			float waterOpacity = film / (1 + film);
			return 1 - (1 - waterOpacity) * (1 - Cover(snow, slush));
		}
	}
}
