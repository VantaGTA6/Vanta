using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;

namespace Vanta.Core.Utilities;

public static class PerfTest
{
	public static void KeyPerfTest()
	{
		Random random = new Random(42);
		int num = 100;
		int minValue = 5;
		int maxValue = 23;
		int num2 = 1000000;
		int num3 = 10;
		bool flag = true;
		Dictionary<object, string> dictionary = new Dictionary<object, string>(num);
		Dictionary<object, string> dictionary2 = new Dictionary<object, string>(num);
		Dictionary<string, string> dictionary3 = new Dictionary<string, string>(num);
		Dictionary<uint, string> dictionary4 = new Dictionary<uint, string>(num);
		Dictionary<JenkHash, string> dictionary5 = new Dictionary<JenkHash, string>(num);
		object[] array = new object[num];
		string[] array2 = new string[num];
		uint[] array3 = new uint[num];
		JenkHash[] array4 = new JenkHash[num];
		string text = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz `1234567890-=~!@#$%^&*()_+[]\\{}|;':,./<>?";
		int[] array5 = new int[num2];
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = new StringBuilder();
		Stopwatch stopwatch = new Stopwatch();
		stopwatch.Start();
		for (int i = 0; i < num3; i++)
		{
			if (flag)
			{
				dictionary.Clear();
				dictionary2.Clear();
				dictionary3.Clear();
				dictionary4.Clear();
				dictionary5.Clear();
			}
			StringBuilder stringBuilder3 = new StringBuilder();
			for (int j = 0; j < num; j++)
			{
				stringBuilder3.Clear();
				int num4 = random.Next(minValue, maxValue);
				for (int k = 0; k < num4; k++)
				{
					stringBuilder3.Append(text[random.Next(text.Length)]);
				}
				string text2 = stringBuilder3.ToString();
				array[j] = new object();
				array2[j] = text2;
				array3[j] = JenkHash.GenHash(text2);
				array4[j] = JenkHash.GenHash(text2);
			}
			for (int l = 0; l < num2; l++)
			{
				array5[l] = random.Next(num);
			}
			for (int m = 0; m < num; m++)
			{
				object key = array[m];
				string value = array2[m];
				dictionary[key] = value;
			}
			stopwatch.Restart();
			for (int n = 0; n < num; n++)
			{
				object key2 = array[n];
				string value2 = array2[n];
				dictionary2[key2] = value2;
			}
			double num5 = stopwatch.Elapsed.TotalSeconds / (double)num;
			stopwatch.Restart();
			for (int num6 = 0; num6 < num; num6++)
			{
				string text3 = array2[num6];
				_ = array3[num6];
				dictionary3[text3] = text3;
			}
			double num7 = stopwatch.Elapsed.TotalSeconds / (double)num;
			stopwatch.Restart();
			for (int num8 = 0; num8 < num; num8++)
			{
				string value3 = array2[num8];
				uint key3 = array3[num8];
				dictionary4[key3] = value3;
			}
			double num9 = stopwatch.Elapsed.TotalSeconds / (double)num;
			stopwatch.Restart();
			for (int num10 = 0; num10 < num; num10++)
			{
				string value4 = array2[num10];
				JenkHash key4 = array4[num10];
				dictionary5[key4] = value4;
			}
			double num11 = stopwatch.Elapsed.TotalSeconds / (double)num;
			stopwatch.Restart();
			for (int num12 = 0; num12 < num2; num12++)
			{
				int num13 = array5[num12];
				object key5 = array[num13];
				_ = dictionary2[key5];
			}
			double num14 = stopwatch.Elapsed.TotalSeconds / (double)num2;
			stopwatch.Restart();
			for (int num15 = 0; num15 < num2; num15++)
			{
				int num16 = array5[num15];
				string key6 = array2[num16];
				_ = dictionary3[key6];
			}
			double num17 = stopwatch.Elapsed.TotalSeconds / (double)num2;
			stopwatch.Restart();
			for (int num18 = 0; num18 < num2; num18++)
			{
				int num19 = array5[num18];
				uint key7 = array3[num19];
				_ = dictionary4[key7];
			}
			double num20 = stopwatch.Elapsed.TotalSeconds / (double)num2;
			stopwatch.Restart();
			for (int num21 = 0; num21 < num2; num21++)
			{
				int num22 = array5[num21];
				JenkHash key8 = array4[num22];
				_ = dictionary5[key8];
			}
			double num23 = stopwatch.Elapsed.TotalSeconds / (double)num2;
			InlineArray4<object> buffer = default;
			buffer[0] = num5;
			buffer[1] = num7;
			buffer[2] = num9;
			buffer[3] = num11;
			stringBuilder.AppendFormat("obj:{0}   str:{1}   int:{2}   hash:{3}", (ReadOnlySpan<object?>)buffer);
			stringBuilder.AppendLine();
			InlineArray4<object> buffer2 = default;
			buffer2[0] = num14;
			buffer2[1] = num17;
			buffer2[2] = num20;
			buffer2[3] = num23;
			stringBuilder2.AppendFormat("obj:{0}   str:{1}   int:{2}   hash:{3}", (ReadOnlySpan<object?>)buffer2);
			stringBuilder2.AppendLine();
		}
		_ = stringBuilder.ToString() + stringBuilder2.ToString();
	}
}
