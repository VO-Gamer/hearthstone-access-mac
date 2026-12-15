using System;
using System.Collections.Generic;
using System.IO;

namespace Accessibility
{
    public class WavFileParser
    {
        public uint SampleRate { get; private set; }
        public ushort Channels { get; private set; }
        public ushort BitsPerSample { get; private set; }
        public ushort AudioFormat { get; private set; }
        public float[] Samples { get; private set; }

        public void Load(string filePath)
        {
            AccessibilityUtils.LogDebug($"Loading {filePath}");
            using (var reader = new BinaryReader(File.Open(filePath, FileMode.Open)))
            {
                // Read RIFF header
                string riff = new string(reader.ReadChars(4));
                if (riff != "RIFF")
                    throw new FormatException("Not a valid WAV file.");

                reader.ReadUInt32(); // Skip file size
                string wave = new string(reader.ReadChars(4));
                if (wave != "WAVE")
                    throw new FormatException("Not a valid WAV file.");

                bool formatChunkFound = false;
                bool dataChunkFound = false;
                var allData = new List<byte>();

                // Read chunks
                while (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    string chunkId = new string(reader.ReadChars(4));
                    uint chunkSize = reader.ReadUInt32();

                    if (chunkId == "fmt ")
                    {
                        // Parse format chunk
                        AudioFormat = reader.ReadUInt16();
                        if (AudioFormat != 1 && AudioFormat != 3)
                            throw new NotSupportedException("Only PCM and IEEE float formats are supported.");

                        Channels = reader.ReadUInt16();
                        SampleRate = reader.ReadUInt32();
                        reader.BaseStream.Seek(6, SeekOrigin.Current); // Skip byte rate and block align
                        BitsPerSample = reader.ReadUInt16();

                        AccessibilityUtils.LogDebug($"Channels = {Channels}, SampleRate = {SampleRate}, BitsPerSample = {BitsPerSample}");

                        // Skip any remaining format chunk data
                        if (chunkSize > 16)
                            reader.ReadBytes((int)(chunkSize - 16));

                        formatChunkFound = true;
                    }
                    else if (chunkId == "data")
                    {
                        // Read all data chunks
                        byte[] chunkData = reader.ReadBytes((int)chunkSize);
                        allData.AddRange(chunkData);
                        dataChunkFound = true;

                        AccessibilityUtils.LogDebug($"{allData.Count} bytes read");
                    }
                    else
                    {
                        // Skip unknown chunks
                        reader.BaseStream.Seek(chunkSize, SeekOrigin.Current);
                    }

                    if (formatChunkFound && dataChunkFound)
                        break;
                }

                if (!formatChunkFound)
                    throw new FormatException("Format chunk not found.");
                if (!dataChunkFound)
                    throw new FormatException("Data chunk not found.");

                // Convert raw bytes to float samples
                var samplesList = new List<float>();
                byte[] dataChunkBytes = allData.ToArray();

                using (var dataReader = new BinaryReader(new MemoryStream(dataChunkBytes)))
                {
                    while (dataReader.BaseStream.Position < dataReader.BaseStream.Length)
                    {
                        switch (BitsPerSample)
                        {
                            case 8: // 8-bit unsigned
                                byte byteSample = dataReader.ReadByte();
                                samplesList.Add((byteSample - 128) / 128f);
                                break;

                            case 16: // 16-bit signed
                                short shortSample = dataReader.ReadInt16();
                                samplesList.Add(shortSample / 32768f);
                                break;

                            case 24 when AudioFormat == 1: //24-bit signed
                                byte low = dataReader.ReadByte();
                                int high = dataReader.ReadInt16() << 8;
                                samplesList.Add((high | low) / 8388608f);
                                break;

                            case 32 when AudioFormat == 1: // 32-bit signed
                                int intSample = dataReader.ReadInt32();
                                samplesList.Add(intSample / 2147483648f);
                                break;

                            case 32 when AudioFormat == 3: // 32-bit float
                                float floatSample = dataReader.ReadSingle();
                                samplesList.Add(floatSample);
                                break;

                            default:
                                throw new NotSupportedException(
                                    $"Unsupported audio format: {BitsPerSample}-bit {(AudioFormat == 1 ? "PCM" : "Float")}");
                        }
                    }
                }

                Samples = samplesList.ToArray();

                for (int i = 0; i < 10; i++)
                {
                    AccessibilityUtils.LogDebug($"Samples[{i}] = {Samples[i]}");
                }
            }
        }
    }
}