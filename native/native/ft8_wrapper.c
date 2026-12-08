/*
 * Small C ABI around kgoba/ft8_lib (MIT).
 *
 * The wrapper deliberately exposes one-shot decode/encode calls.  The app
 * owns the 15 s (FT8) or 7.5 s (FT4) audio window, which keeps the interop
 * surface tiny.
 */
#include <math.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#include "ft8/constants.h"
#include "ft8/decode.h"
#include "ft8/encode.h"
#include "ft8/message.h"
#include "common/monitor.h"

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

/* MSVC 2019 does not provide stpcpy; ft8_lib's message.c uses it. */
char* stpcpy(char* dst, const char* src)
{
    while ((*dst = *src) != '\0')
    {
        ++dst;
        ++src;
    }
    return dst;
}

#define FT8_API __declspec(dllexport)
#define FT8_WRAPPER_TEXT 48
#define FT8_WRAPPER_MAX_RESULTS 50

typedef struct
{
    float freq;
    float time;
    float snr;
    char text[FT8_WRAPPER_TEXT];
} ft8_decoded_t;

static bool wrapper_lookup(ftx_callsign_hash_type_t type, uint32_t hash, char* callsign)
{
    (void)type;
    (void)hash;
    callsign[0] = '\0';
    return false;
}

static void wrapper_save(const char* callsign, uint32_t hash)
{
    (void)callsign;
    (void)hash;
}

static ftx_callsign_hash_interface_t wrapper_hash_if = {
    wrapper_lookup,
    wrapper_save,
};

/* GFSK synthesis, adapted from ft8_lib's MIT demo/gen_ft8.c. */
#define GFSK_CONST_K 5.336446f

static void gfsk_pulse(int n_spsym, float symbol_bt, float* pulse)
{
    int i;
    for (i = 0; i < 3 * n_spsym; ++i)
    {
        float t = i / (float)n_spsym - 1.5f;
        float arg1 = GFSK_CONST_K * symbol_bt * (t + 0.5f);
        float arg2 = GFSK_CONST_K * symbol_bt * (t - 0.5f);
        pulse[i] = (erff(arg1) - erff(arg2)) / 2;
    }
}

static void synth_gfsk(const uint8_t* symbols, int n_sym, float f0, float symbol_bt,
                       float symbol_period, int signal_rate, float* signal)
{
    int n_spsym = (int)(0.5f + signal_rate * symbol_period);
    int n_wave = n_sym * n_spsym;
    int n_pulse = 3 * n_spsym;
    float hmod = 1.0f;
    float dphi_peak = 2 * (float)M_PI * hmod / n_spsym;
    float* dphi = (float*)malloc((n_wave + 2 * n_spsym) * sizeof(float));
    float* pulse = (float*)malloc(n_pulse * sizeof(float));
    int i, j, k;
    float phi = 0;

    if (dphi == NULL || pulse == NULL)
    {
        free(dphi);
        free(pulse);
        return;
    }

    for (i = 0; i < n_wave + 2 * n_spsym; ++i)
        dphi[i] = 2 * (float)M_PI * f0 / signal_rate;

    gfsk_pulse(n_spsym, symbol_bt, pulse);

    for (i = 0; i < n_sym; ++i)
    {
        int ib = i * n_spsym;
        for (j = 0; j < n_pulse; ++j)
            dphi[j + ib] += dphi_peak * symbols[i] * pulse[j];
    }

    for (j = 0; j < 2 * n_spsym; ++j)
    {
        dphi[j] += dphi_peak * pulse[j + n_spsym] * symbols[0];
        dphi[j + n_sym * n_spsym] += dphi_peak * pulse[j] * symbols[n_sym - 1];
    }

    for (k = 0; k < n_wave; ++k)
    {
        signal[k] = sinf(phi);
        phi = fmodf(phi + dphi[k + n_spsym], 2 * (float)M_PI);
    }

    {
        int n_ramp = n_spsym / 8;
        for (i = 0; i < n_ramp; ++i)
        {
            float env = (1 - cosf(2 * (float)M_PI * i / (2 * n_ramp))) / 2;
            signal[i] *= env;
            signal[n_wave - 1 - i] *= env;
        }
    }

    free(dphi);
    free(pulse);
}

/*
 * Decode one complete slot.  Returns the number of results written, or a
 * negative value on invalid arguments.
 */
FT8_API int ft8_decode_audio(const float* audio, int sample_count, int sample_rate,
                     int protocol, float fmin, float fmax,
                     ft8_decoded_t* results, int max_results)
{
    monitor_config_t cfg;
    monitor_t mon;
    ftx_callsign_hash_interface_t hash_if;
    ftx_candidate_t candidates[FT8_WRAPPER_MAX_RESULTS];
    int blocks;
    int num_candidates;
    int num_results = 0;
    int i;

    if (audio == NULL || sample_count <= 0 || sample_rate <= 0 || results == NULL || max_results <= 0)
        return -1;
    if (protocol != FTX_PROTOCOL_FT4 && protocol != FTX_PROTOCOL_FT8)
        return -2;

    memset(&cfg, 0, sizeof(cfg));
    cfg.f_min = fmin;
    cfg.f_max = fmax;
    cfg.sample_rate = sample_rate;
    cfg.time_osr = 2;
    cfg.freq_osr = 2;
    cfg.protocol = (ftx_protocol_t)protocol;

    monitor_init(&mon, &cfg);
    if (mon.wf.mag == NULL)
        return -3;

    blocks = sample_count / mon.block_size;
    if (blocks > mon.wf.max_blocks)
        blocks = mon.wf.max_blocks;

    for (i = 0; i < blocks; ++i)
        monitor_process(&mon, audio + i * mon.block_size);

    hash_if.lookup_hash = wrapper_lookup;
    hash_if.save_hash = wrapper_save;

    num_candidates = ftx_find_candidates(&mon.wf, FT8_WRAPPER_MAX_RESULTS, candidates, 10);
    for (i = 0; i < num_candidates && num_results < max_results; ++i)
    {
        ftx_message_t message;
        ftx_decode_status_t status;
        char text[FTX_MAX_MESSAGE_LENGTH + 1];
        ftx_message_offsets_t offsets;

        memset(&message, 0, sizeof(message));
        memset(&status, 0, sizeof(status));
        if (!ftx_decode_candidate(&mon.wf, &candidates[i], 25, &message, &status))
            continue;

        memset(text, 0, sizeof(text));
        if (ftx_message_decode(&message, &hash_if, text, &offsets) != FTX_MESSAGE_RC_OK)
            continue;

        /* The same transmission is often found on adjacent sync offsets. */
        {
            float freq = (mon.min_bin + candidates[i].freq_offset +
                          (float)candidates[i].freq_sub / mon.wf.freq_osr) / mon.symbol_period;
            int duplicate = 0;
            int j;
            for (j = 0; j < num_results; ++j)
            {
                if (strcmp(results[j].text, text) == 0 && fabsf(results[j].freq - freq) < 12.0f)
                {
                    duplicate = 1;
                    break;
                }
            }
            if (duplicate)
                continue;

            memset(&results[num_results], 0, sizeof(results[num_results]));
            results[num_results].freq = freq;
            results[num_results].time = (candidates[i].time_offset +
                                         (float)candidates[i].time_sub / mon.wf.time_osr) * mon.symbol_period;
            results[num_results].snr = candidates[i].score * 0.5f;
            strncpy(results[num_results].text, text, FT8_WRAPPER_TEXT - 1);
            num_results++;
        }
    }

    monitor_free(&mon);
    return num_results;
}

/*
 * Encode a message and return mono float samples at 12 kHz.  The caller pads
 * to the slot length.  Returns sample count, or a negative error code.
 */
FT8_API int ft8_encode_text(const char* text, int protocol, float tone_hz, float* samples, int max_samples)
{
    ftx_message_t message;
    ftx_message_rc_t rc;
    uint8_t tones[FT4_NN];
    int num_tones;
    float symbol_period;
    float symbol_bt;
    int n_spsym;
    int num_samples;
    ftx_callsign_hash_interface_t hash_if;

    if (text == NULL || samples == NULL || max_samples <= 0)
        return -1;
    if (protocol != FTX_PROTOCOL_FT4 && protocol != FTX_PROTOCOL_FT8)
        return -2;

    hash_if.lookup_hash = wrapper_lookup;
    hash_if.save_hash = wrapper_save;

    memset(&message, 0, sizeof(message));
    rc = ftx_message_encode(&message, &hash_if, text);
    if (rc != FTX_MESSAGE_RC_OK)
        return -3;

    memset(tones, 0, sizeof(tones));
    if (protocol == FTX_PROTOCOL_FT4)
    {
        ft4_encode(message.payload, tones);
        num_tones = FT4_NN;
        symbol_period = FT4_SYMBOL_PERIOD;
        symbol_bt = 1.0f;
    }
    else
    {
        ft8_encode(message.payload, tones);
        num_tones = FT8_NN;
        symbol_period = FT8_SYMBOL_PERIOD;
        symbol_bt = 2.0f;
    }

    n_spsym = (int)(0.5f + 12000 * symbol_period);
    num_samples = num_tones * n_spsym;
    if (num_samples > max_samples)
        return -4;

    memset(samples, 0, (size_t)num_samples * sizeof(float));
    synth_gfsk(tones, num_tones, tone_hz, symbol_bt, symbol_period, 12000, samples);
    return num_samples;
}
