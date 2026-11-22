#include <SDL.h>
#include <SDL_gamecontroller.h>
#include "runtime_api.hpp"
#include <algorithm>
#include <cstdlib>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>

namespace {

constexpr int kWindowWidth = 768;
constexpr int kWindowHeight = 672;
constexpr int kPixelCapacity = 512 * 512;
constexpr int kAudioCapacity = 8192;
constexpr int kFrameMs = 1000 / 60;

constexpr uint8_t kButtonI = 1u << 0;
constexpr uint8_t kButtonII = 1u << 1;
constexpr uint8_t kButtonSelect = 1u << 2;
constexpr uint8_t kButtonRun = 1u << 3;
constexpr uint8_t kButtonUp = 1u << 4;
constexpr uint8_t kButtonRight = 1u << 5;
constexpr uint8_t kButtonDown = 1u << 6;
constexpr uint8_t kButtonLeft = 1u << 7;

struct Context {
    SDL_Window* window = nullptr;
    SDL_Renderer* renderer = nullptr;
    SDL_Texture* texture = nullptr;
    SDL_AudioDeviceID audio = 0;
    SDL_GameController* controller = nullptr;
    void* session = nullptr;
    std::vector<uint32_t> pixels;
    std::vector<int16_t> audio_buffer;
    uint32_t texture_width = 0;
    uint32_t texture_height = 0;
    bool quit = false;
};

uint8_t read_buttons(SDL_GameController* controller) {
    const Uint8* keys = SDL_GetKeyboardState(nullptr);
    auto down = [&](SDL_Scancode code) { return keys[code] != 0; };
    uint8_t buttons = 0;
    if (down(SDL_SCANCODE_Z) || down(SDL_SCANCODE_J)) buttons |= kButtonI;
    if (down(SDL_SCANCODE_X) || down(SDL_SCANCODE_K)) buttons |= kButtonII;
    if (down(SDL_SCANCODE_RSHIFT) || down(SDL_SCANCODE_BACKSPACE)) buttons |= kButtonSelect;
    if (down(SDL_SCANCODE_RETURN) || down(SDL_SCANCODE_SPACE) || down(SDL_SCANCODE_KP_ENTER)) buttons |= kButtonRun;
    if (down(SDL_SCANCODE_UP) || down(SDL_SCANCODE_W)) buttons |= kButtonUp;
    if (down(SDL_SCANCODE_RIGHT) || down(SDL_SCANCODE_D)) buttons |= kButtonRight;
    if (down(SDL_SCANCODE_DOWN) || down(SDL_SCANCODE_S)) buttons |= kButtonDown;
    if (down(SDL_SCANCODE_LEFT) || down(SDL_SCANCODE_A)) buttons |= kButtonLeft;
    if (controller) {
        auto pad = [&](SDL_GameControllerButton button) {
            return SDL_GameControllerGetButton(controller, button) != 0;
        };
        if (pad(SDL_CONTROLLER_BUTTON_A) || pad(SDL_CONTROLLER_BUTTON_Y)) buttons |= kButtonI;
        if (pad(SDL_CONTROLLER_BUTTON_B) || pad(SDL_CONTROLLER_BUTTON_X)) buttons |= kButtonII;
        if (pad(SDL_CONTROLLER_BUTTON_BACK)) buttons |= kButtonSelect;
        if (pad(SDL_CONTROLLER_BUTTON_START)) buttons |= kButtonRun;
        if (pad(SDL_CONTROLLER_BUTTON_DPAD_UP)) buttons |= kButtonUp;
        if (pad(SDL_CONTROLLER_BUTTON_DPAD_RIGHT)) buttons |= kButtonRight;
        if (pad(SDL_CONTROLLER_BUTTON_DPAD_DOWN)) buttons |= kButtonDown;
        if (pad(SDL_CONTROLLER_BUTTON_DPAD_LEFT)) buttons |= kButtonLeft;
    }
    return buttons;
}

void handle_events(Context& ctx) {
    SDL_Event event;
    while (SDL_PollEvent(&event)) {
        if (event.type == SDL_QUIT) ctx.quit = true;
        if (event.type == SDL_KEYDOWN) {
            if (event.key.keysym.sym == SDLK_ESCAPE) ctx.quit = true;
            if (event.key.keysym.sym == SDLK_f) {
                Uint32 flags = SDL_GetWindowFlags(ctx.window);
                bool fullscreen = (flags & SDL_WINDOW_FULLSCREEN_DESKTOP) != 0;
                SDL_SetWindowFullscreen(ctx.window, fullscreen ? 0 : SDL_WINDOW_FULLSCREEN_DESKTOP);
            }
        }
        if (event.type == SDL_CONTROLLERDEVICEADDED && !ctx.controller) {
            ctx.controller = SDL_GameControllerOpen(event.cdevice.which);
        }
        if (event.type == SDL_CONTROLLERDEVICEREMOVED && ctx.controller) {
            if (SDL_GameControllerGetJoystick(ctx.controller) == SDL_JoystickFromInstanceID(event.cdevice.which)) {
                SDL_GameControllerClose(ctx.controller);
                ctx.controller = nullptr;
            }
        }
        if (event.type == SDL_WINDOWEVENT && event.window.event == SDL_WINDOWEVENT_CLOSE) ctx.quit = true;
    }
}

bool ensure_texture(Context& ctx, uint32_t width, uint32_t height) {
    if (ctx.texture && width == ctx.texture_width && height == ctx.texture_height) return true;
    if (ctx.texture) SDL_DestroyTexture(ctx.texture);
    ctx.texture = SDL_CreateTexture(ctx.renderer, SDL_PIXELFORMAT_ARGB8888,
                                    SDL_TEXTUREACCESS_STREAMING, width, height);
    if (!ctx.texture) {
        std::fprintf(stderr, "SDL_CreateTexture: %s\n", SDL_GetError());
        return false;
    }
    ctx.texture_width = width;
    ctx.texture_height = height;
    return true;
}

int run(const char* path, int max_frames) {
    Context ctx;
    ctx.pixels.resize(kPixelCapacity);
    ctx.audio_buffer.resize(kAudioCapacity);

    ctx.session = de_runtime_open(path);
    if (!ctx.session) {
        std::fprintf(stderr, "Nao foi possivel abrir a midia: %s\n", de_runtime_error(nullptr));
        return 1;
    }

    if (SDL_Init(SDL_INIT_VIDEO | SDL_INIT_AUDIO | SDL_INIT_GAMECONTROLLER | SDL_INIT_EVENTS) != 0) {
        std::fprintf(stderr, "SDL_Init: %s\n", SDL_GetError());
        de_runtime_close(ctx.session);
        return 1;
    }

    ctx.window = SDL_CreateWindow("Dungeon Explorer - PC Engine", SDL_WINDOWPOS_CENTERED,
                                  SDL_WINDOWPOS_CENTERED, kWindowWidth, kWindowHeight,
                                  SDL_WINDOW_SHOWN | SDL_WINDOW_RESIZABLE);
    if (!ctx.window) {
        std::fprintf(stderr, "SDL_CreateWindow: %s\n", SDL_GetError());
        SDL_Quit();
        de_runtime_close(ctx.session);
        return 1;
    }

    ctx.renderer = SDL_CreateRenderer(ctx.window, -1,
                                      SDL_RENDERER_ACCELERATED | SDL_RENDERER_PRESENTVSYNC);
    if (!ctx.renderer) ctx.renderer = SDL_CreateRenderer(ctx.window, -1, SDL_RENDERER_SOFTWARE);
    if (!ctx.renderer) {
        std::fprintf(stderr, "SDL_CreateRenderer: %s\n", SDL_GetError());
        SDL_DestroyWindow(ctx.window);
        SDL_Quit();
        de_runtime_close(ctx.session);
        return 1;
    }
    SDL_SetRenderDrawColor(ctx.renderer, 12, 14, 18, 255);
    SDL_RenderSetLogicalSize(ctx.renderer, 256, 224);
    SDL_RenderSetIntegerScale(ctx.renderer, SDL_TRUE);

    SDL_AudioSpec want = {};
    want.freq = 48000;
    want.format = AUDIO_S16SYS;
    want.channels = 2;
    want.samples = 2048;
    ctx.audio = SDL_OpenAudioDevice(nullptr, 0, &want, nullptr, 0);
    if (ctx.audio == 0) std::fprintf(stderr, "Audio indisponivel: %s\n", SDL_GetError());
    else SDL_PauseAudioDevice(ctx.audio, 0);

    for (int i = 0; i < SDL_NumJoysticks(); i++) {
        if (SDL_IsGameController(i)) {
            ctx.controller = SDL_GameControllerOpen(i);
            break;
        }
    }

    std::printf("Dungeon Explorer - controles: setas/WASD, Z/J = I, X/K = II, Shift/Backspace = Select, Enter/Espaco = Run, F = tela cheia, Esc = sair\n");

    Uint32 next = SDL_GetTicks();
    int result = 0;
    int frames = 0;
    while (!ctx.quit) {
        handle_events(ctx);
        if (ctx.quit) break;

        Uint32 now = SDL_GetTicks();
        if (now < next) {
            SDL_Delay(next - now);
            continue;
        }
        next = now + kFrameMs;

        uint8_t buttons = read_buttons(ctx.controller);
        FrameInfo info = {};
        if (de_runtime_frame(ctx.session, &buttons, ctx.pixels.data(),
                             kPixelCapacity, ctx.audio_buffer.data(),
                             kAudioCapacity, &info) != 0) {
            std::fprintf(stderr, "Runtime parou: %s\n", de_runtime_error(ctx.session));
            result = 1;
            break;
        }
        if (!ensure_texture(ctx, info.width, info.height)) {
            result = 1;
            break;
        }
        SDL_UpdateTexture(ctx.texture, nullptr, ctx.pixels.data(),
                          static_cast<int>(info.width * sizeof(uint32_t)));
        SDL_RenderClear(ctx.renderer);
        SDL_RenderCopy(ctx.renderer, ctx.texture, nullptr, nullptr);
        SDL_RenderPresent(ctx.renderer);
        if (ctx.audio != 0 && info.audio_samples > 0) {
            SDL_QueueAudio(ctx.audio, ctx.audio_buffer.data(),
                           info.audio_samples * sizeof(int16_t));
        }
        if (max_frames > 0 && ++frames >= max_frames) break;
    }

    if (ctx.audio != 0) SDL_CloseAudioDevice(ctx.audio);
    if (ctx.controller) SDL_GameControllerClose(ctx.controller);
    if (ctx.texture) SDL_DestroyTexture(ctx.texture);
    SDL_DestroyRenderer(ctx.renderer);
    SDL_DestroyWindow(ctx.window);
    SDL_Quit();
    de_runtime_close(ctx.session);
    return result;
}

}  // namespace

int main(int argc, char** argv) {
    const char* media = nullptr;
    int frames = 0;
    for (int i = 1; i < argc; i++) {
        if (!std::strcmp(argv[i], "--media") && i + 1 < argc) media = argv[++i];
        else if (!std::strcmp(argv[i], "--frames") && i + 1 < argc) frames = std::atoi(argv[++i]);
        else if (!std::strcmp(argv[i], "--help")) {
            std::printf("Uso: dungeon-explorer --media <arquivo.pce> [--frames N]\n");
            return 0;
        } else if (argv[i][0] != '-') media = argv[i];
    }
    if (!media) {
        std::fprintf(stderr, "Uso: dungeon-explorer --media <arquivo.pce> [--frames N]\n");
        return 2;
    }
    return run(media, frames);
}
