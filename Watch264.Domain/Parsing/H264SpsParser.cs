using Watch264.Domain.Entities;

namespace Watch264.Domain.Parsing;

/// <summary>
/// Parses ISO/IEC 14496-10 (H.264) Sequence Parameter Set (SPS) NAL units
/// to extract profile, level, dimensions, chroma format, bit depth, and VUI timing.
/// </summary>
public sealed class H264SpsParser : IH264SpsParser
{
    public H264SpsInfo? Parse(ReadOnlySpan<byte> nalUnitBytes)
    {
        if (nalUnitBytes.IsEmpty)
        {
            return null;
        }

        int offset = AnnexBStartCodeMatcher.MatchStartCode(nalUnitBytes, 0, nalUnitBytes.Length);
        if (offset >= nalUnitBytes.Length)
        {
            return null;
        }

        byte nalHeader = nalUnitBytes[offset];
        if ((H264NalUnitType)(nalHeader & 0x1F) != H264NalUnitType.Sps)
        {
            return null;
        }

        byte[] rbsp = BitReader.StripEmulationPreventionBytes(nalUnitBytes[(offset + 1)..]);
        if (rbsp.Length < 3)
        {
            return null;
        }

        var reader = new BitReader(rbsp);
        if (!reader.HasBits(24))
        {
            return null;
        }

        int profileIdc = (int)reader.ReadBits(8);
        reader.SkipBits(8); // constraint_set0..5_flag + reserved_zero_2bits
        int levelIdc = (int)reader.ReadBits(8);
        _ = reader.ReadUE(); // seq_parameter_set_id

        int chromaFormatIdc = 1;
        int separateColourPlaneFlag = 0;
        int bitDepthLuma = 8;
        int bitDepthChroma = 8;

        if (IsHighProfile(profileIdc))
        {
            chromaFormatIdc = (int)reader.ReadUE();
            if (chromaFormatIdc == 3)
            {
                separateColourPlaneFlag = reader.ReadBit();
            }

            bitDepthLuma = (int)reader.ReadUE() + 8;
            bitDepthChroma = (int)reader.ReadUE() + 8;
            reader.SkipBits(1); // qpprime_y_zero_transform_bypass_flag
            int seqScalingMatrixPresentFlag = reader.ReadBit();
            if (seqScalingMatrixPresentFlag != 0)
            {
                int listCount = chromaFormatIdc != 3 ? 8 : 12;
                for (int i = 0; i < listCount; i++)
                {
                    if (reader.ReadBit() != 0)
                    {
                        SkipScalingList(ref reader, i < 6 ? 16 : 64);
                    }
                }
            }
        }

        _ = reader.ReadUE(); // log2_max_frame_num_minus4
        uint picOrderCntType = reader.ReadUE();
        if (picOrderCntType == 0)
        {
            _ = reader.ReadUE(); // log2_max_pic_order_cnt_lsb_minus4
        }
        else if (picOrderCntType == 1)
        {
            reader.SkipBits(1); // delta_pic_order_always_zero_flag
            _ = reader.ReadSE();  // offset_for_non_ref_pic
            _ = reader.ReadSE();  // offset_for_top_to_bottom_field
            uint numRefFramesInPicOrderCntCycle = reader.ReadUE();
            uint safeCount = Math.Min(numRefFramesInPicOrderCntCycle, 256);
            for (uint i = 0; i < safeCount && reader.HasBits(1); i++)
            {
                _ = reader.ReadSE();
            }
        }

        _ = reader.ReadUE(); // max_num_ref_frames
        reader.SkipBits(1); // gaps_in_frame_num_value_allowed_flag

        uint picWidthInMbsMinus1 = reader.ReadUE();
        uint picHeightInMapUnitsMinus1 = reader.ReadUE();
        int frameMbsOnlyFlag = reader.ReadBit();
        if (frameMbsOnlyFlag == 0)
        {
            reader.SkipBits(1); // mb_adaptive_frame_field_flag
        }

        reader.SkipBits(1); // direct_8x8_inference_flag

        int cropLeft = 0, cropRight = 0, cropTop = 0, cropBottom = 0;
        if (reader.ReadBit() != 0) // frame_cropping_flag
        {
            cropLeft = (int)reader.ReadUE();
            cropRight = (int)reader.ReadUE();
            cropTop = (int)reader.ReadUE();
            cropBottom = (int)reader.ReadUE();
        }

        int chromaArrayType = separateColourPlaneFlag == 0 ? chromaFormatIdc : 0;
        int cropUnitX;
        int cropUnitY;
        if (chromaArrayType == 0)
        {
            cropUnitX = 1;
            cropUnitY = 2 - frameMbsOnlyFlag;
        }
        else
        {
            int subWidthC = (chromaFormatIdc == 1 || chromaFormatIdc == 2) ? 2 : 1;
            int subHeightC = chromaFormatIdc == 1 ? 2 : 1;
            cropUnitX = subWidthC;
            cropUnitY = subHeightC * (2 - frameMbsOnlyFlag);
        }

        int rawWidth = (int)((picWidthInMbsMinus1 + 1) * 16);
        int rawHeight = (int)((picHeightInMapUnitsMinus1 + 1) * 16 * (2 - frameMbsOnlyFlag));
        int width = rawWidth - ((cropLeft + cropRight) * cropUnitX);
        int height = rawHeight - ((cropTop + cropBottom) * cropUnitY);

        if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
        {
            return null;
        }

        bool hasVuiTiming = false;
        double vuiFps = 0;
        bool fixedFrameRateFlag = false;

        if (reader.HasBits(1) && reader.ReadBit() != 0) // vui_parameters_present_flag
        {
            ParseVuiTiming(ref reader, out hasVuiTiming, out vuiFps, out fixedFrameRateFlag);
        }

        return new H264SpsInfo
        {
            ProfileIdc = profileIdc,
            ProfileName = GetProfileName(profileIdc),
            LevelIdc = levelIdc,
            LevelText = FormatLevel(levelIdc),
            Width = width,
            Height = height,
            ChromaFormatIdc = chromaFormatIdc,
            ChromaFormatName = GetChromaFormatName(chromaFormatIdc),
            BitDepthLuma = bitDepthLuma,
            BitDepthChroma = bitDepthChroma,
            HasVuiTiming = hasVuiTiming,
            VuiFps = vuiFps,
            FixedFrameRateFlag = fixedFrameRateFlag
        };
    }

    private static bool IsHighProfile(int profileIdc) =>
        profileIdc is 100 or 110 or 122 or 244 or 44 or 83 or 86 or 118 or 128 or 138 or 139 or 134 or 135;

    private static void SkipScalingList(ref BitReader reader, int sizeOfScalingList)
    {
        int lastScale = 8;
        int nextScale = 8;
        for (int j = 0; j < sizeOfScalingList && reader.HasBits(1); j++)
        {
            if (nextScale != 0)
            {
                int deltaScale = reader.ReadSE();
                nextScale = (lastScale + deltaScale + 256) % 256;
            }

            lastScale = nextScale == 0 ? lastScale : nextScale;
        }
    }

    private static void ParseVuiTiming(
        ref BitReader reader,
        out bool hasVuiTiming,
        out double vuiFps,
        out bool fixedFrameRateFlag)
    {
        hasVuiTiming = false;
        vuiFps = 0;
        fixedFrameRateFlag = false;

        if (!reader.HasBits(1))
        {
            return;
        }

        if (reader.ReadBit() != 0) // aspect_ratio_info_present_flag
        {
            uint aspectRatioIdc = reader.ReadBits(8);
            if (aspectRatioIdc == 255) // Extended_SAR
            {
                reader.SkipBits(32);
            }
        }

        if (reader.ReadBit() != 0) // overscan_info_present_flag
        {
            reader.SkipBits(1);
        }

        if (reader.ReadBit() != 0) // video_signal_type_present_flag
        {
            reader.SkipBits(4); // video_format (3) + video_full_range_flag (1)
            if (reader.ReadBit() != 0) // colour_description_present_flag
            {
                reader.SkipBits(24); // colour_primaries (8) + transfer_characteristics (8) + matrix_coefficients (8)
            }
        }

        if (reader.ReadBit() != 0) // chroma_loc_info_present_flag
        {
            _ = reader.ReadUE(); // chroma_sample_loc_type_top_field
            _ = reader.ReadUE(); // chroma_sample_loc_type_bottom_field
        }

        if (reader.HasBits(1) && reader.ReadBit() != 0) // timing_info_present_flag
        {
            if (!reader.HasBits(65))
            {
                return;
            }

            uint numUnitsInTick = reader.ReadBits(32);
            uint timeScale = reader.ReadBits(32);
            fixedFrameRateFlag = reader.ReadBit() != 0;

            if (numUnitsInTick > 0 && timeScale > 0)
            {
                double fps = timeScale / (2.0 * numUnitsInTick);
                if (fps is >= 1.0 and <= 240.0)
                {
                    hasVuiTiming = true;
                    vuiFps = fps;
                }
            }
        }
    }

    private static string GetProfileName(int profileIdc) => profileIdc switch
    {
        66 => "Baseline",
        77 => "Main",
        88 => "Extended",
        100 => "High",
        110 => "High 10",
        122 => "High 4:2:2",
        244 => "High 4:4:4 Predictive",
        44 => "CAVLC 4:4:4 Intra",
        _ => $"Profile {profileIdc}"
    };

    private static string FormatLevel(int levelIdc) =>
        levelIdc > 0 ? $"L{levelIdc / 10}.{levelIdc % 10}" : "Unknown";

    private static string GetChromaFormatName(int chromaFormatIdc) => chromaFormatIdc switch
    {
        0 => "Monochrome",
        1 => "4:2:0",
        2 => "4:2:2",
        3 => "4:4:4",
        _ => $"Format {chromaFormatIdc}"
    };
}
