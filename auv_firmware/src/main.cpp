#include "auv_firmware.h"
#include <iostream>
#include <csignal>

AUV::AUVFirmware* g_firmware = nullptr;

void signalHandler(int signal) {
    std::cout << "\n\n收到中断信号，正在关闭..." << std::endl;
    if (g_firmware) {
        g_firmware->stop();
    }
}

int main(int argc, char* argv[]) {
    int port = 8888;
    
    if (argc > 1) {
        try {
            port = std::stoi(argv[1]);
        } catch (...) {
            std::cerr << "无效的端口号，使用默认端口 8888" << std::endl;
            port = 8888;
        }
    }

    std::signal(SIGINT, signalHandler);
#ifdef SIGTERM
    std::signal(SIGTERM, signalHandler);
#endif

    AUV::AUVFirmware firmware(port);
    g_firmware = &firmware;

    if (!firmware.initialize()) {
        std::cerr << "固件初始化失败！" << std::endl;
        return 1;
    }

    firmware.run();

    std::cout << "AUV 固件已关闭。" << std::endl;
    return 0;
}
