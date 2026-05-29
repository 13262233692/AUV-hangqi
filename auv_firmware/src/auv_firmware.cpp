#include "auv_firmware.h"
#include <iostream>
#include <iomanip>
#include <sstream>
#include <ctime>
#include <algorithm>

namespace AUV {

AUVFirmware::AUVFirmware(int udpPort)
    : udpPort_(udpPort), running_(false) {
    std::memset(&status_, 0, sizeof(status_));
}

AUVFirmware::~AUVFirmware() {
    stop();
}

bool AUVFirmware::initialize() {
    nmeaParser_ = std::make_unique<NMEAParser>();
    
    udpReceiver_ = std::make_unique<UDPReceiver>(
        udpPort_,
        [this](const std::string& data) {
            onDataReceived(data);
        }
    );

    if (!udpReceiver_->start()) {
        std::cerr << "Failed to start UDP receiver" << std::endl;
        return false;
    }

    return true;
}

std::string AUVFirmware::getCurrentTimestamp() {
    auto now = std::chrono::system_clock::now();
    std::time_t nowTime = std::chrono::system_clock::to_time_t(now);
    std::tm* tm = std::localtime(&nowTime);
    
    std::ostringstream oss;
    oss << std::setfill('0')
        << std::setw(2) << tm->tm_hour << ":"
        << std::setw(2) << tm->tm_min << ":"
        << std::setw(2) << tm->tm_sec;
    return oss.str();
}

void AUVFirmware::logMessage(const std::string& level, const std::string& message) {
    std::string logEntry = "[" + getCurrentTimestamp() + "] [" + level + "] " + message;
    
    std::lock_guard<std::mutex> lock(statusMutex_);
    logBuffer_.push_back(logEntry);
    if (logBuffer_.size() > MAX_LOG_BUFFER) {
        logBuffer_.pop_front();
    }
    
    std::cout << logEntry << std::endl;
}

void AUVFirmware::onDataReceived(const std::string& data) {
    std::lock_guard<std::mutex> lock(statusMutex_);
    status_.packetsReceived++;
    
    processNMEASentence(data);
}

void AUVFirmware::processNMEASentence(const std::string& sentence) {
    if (sentence.empty() || sentence[0] != '$') {
        status_.invalidPackets++;
        return;
    }

    std::string msgType = nmeaParser_->getMessageType(sentence);
    
    if (msgType == "DBT") {
        SonarData data = nmeaParser_->parseDBT(sentence);
        if (data.isValid) {
            status_.validPackets++;
            status_.currentDepth = data.depthMeters;
            status_.lastUpdateTime = getCurrentTimestamp();
        } else {
            status_.invalidPackets++;
        }
    } else if (msgType == "DPT") {
        SonarData data = nmeaParser_->parseDPT(sentence);
        if (data.isValid) {
            status_.validPackets++;
            status_.currentDepth = data.depthMeters;
            status_.lastUpdateTime = getCurrentTimestamp();
        } else {
            status_.invalidPackets++;
        }
    } else if (msgType == "GGA") {
        PositionData data = nmeaParser_->parseGGA(sentence);
        if (data.isValid) {
            status_.validPackets++;
            status_.latitude = data.latitude;
            status_.longitude = data.longitude;
            status_.lastUpdateTime = getCurrentTimestamp();
        } else {
            status_.invalidPackets++;
        }
    } else if (msgType == "XDR") {
        BuoyancyData data = nmeaParser_->parseXDR(sentence);
        if (data.isValid) {
            status_.validPackets++;
            status_.waterDensity = data.waterDensity;
            status_.densityAnomaly = data.densityAnomaly;
            status_.waterTemperature = data.waterTemperature;
            status_.temperatureAnomaly = data.temperatureAnomaly;
            status_.waterSalinity = data.waterSalinity;
            status_.buoyancyForce = data.buoyancyForce;
            status_.ballastAdjustment = data.ballastAdjustment;
            status_.performanceFactor = data.performanceFactor;
            status_.inPlume = data.inPlume;
            status_.emergencyAscent = data.emergencyAscent;
            status_.lastUpdateTime = getCurrentTimestamp();
        } else {
            status_.invalidPackets++;
        }
    }
}

void AUVFirmware::printStatus() {
    std::lock_guard<std::mutex> lock(statusMutex_);
    
    if (udpReceiver_) {
        status_.reassembledPackets = udpReceiver_->getReassembledPackets();
        status_.discardedPackets = udpReceiver_->getDiscardedPackets();
    }
    
    std::cout << "\n" << std::string(56, '=') << std::endl;
    std::cout << "              AUV 固件状态" << std::endl;
    std::cout << std::string(56, '=') << std::endl;
    std::cout << std::fixed << std::setprecision(3);
    std::cout << " 当前深度:  " << std::setw(12) << status_.currentDepth << " 米" << std::endl;
    std::cout << " 纬度:      " << std::setw(12) << status_.latitude << std::endl;
    std::cout << " 经度:      " << std::setw(12) << status_.longitude << std::endl;
    std::cout << " 最后更新:  " << status_.lastUpdateTime << std::endl;
    std::cout << std::string(56, '-') << std::endl;
    std::cout << " 热液羽流环境:" << std::endl;
    std::cout << "   水密度:       " << std::setw(10) << status_.waterDensity << " kg/m³" << std::endl;
    std::cout << "   密度异常:     " << std::setw(10) << status_.densityAnomaly << " kg/m³" << std::endl;
    std::cout << "   水温:         " << std::setw(10) << status_.waterTemperature << " °C" << std::endl;
    std::cout << "   温度异常:     " << std::setw(10) << status_.temperatureAnomaly << " °C" << std::endl;
    std::cout << "   盐度:         " << std::setw(10) << status_.waterSalinity << " PSU" << std::endl;
    std::cout << "   浮力:         " << std::setw(10) << status_.buoyancyForce << " N" << std::endl;
    std::cout << "   压载调节:     " << std::setw(10) << status_.ballastAdjustment << " N" << std::endl;
    std::cout << "   性能系数:     " << std::setw(10) << status_.performanceFactor << std::endl;
    std::cout << "   羽流区域内:   " << (status_.inPlume ? "是 ⚠" : "否") << std::endl;
    std::cout << "   紧急上浮:     " << (status_.emergencyAscent ? "是 🚨" : "否") << std::endl;
    std::cout << std::string(56, '-') << std::endl;
    std::cout << " NMEA 报文统计:" << std::endl;
    std::cout << "   接收数据包:   " << status_.packetsReceived << std::endl;
    std::cout << "   有效数据包:   " << status_.validPackets << std::endl;
    std::cout << "   无效数据包:   " << status_.invalidPackets << std::endl;
    std::cout << std::string(56, '-') << std::endl;
    std::cout << " UDP 重组统计:" << std::endl;
    std::cout << "   重组成功:     " << status_.reassembledPackets << std::endl;
    std::cout << "   丢弃数据包:   " << status_.discardedPackets << std::endl;
    std::cout << "   缓冲区溢出:   " << status_.bufferOverflows << std::endl;
    std::cout << std::string(56, '=') << "\n" << std::endl;
}

void AUVFirmware::printHelp() {
    std::cout << "\n" << std::string(56, '=') << std::endl;
    std::cout << "          AUV 固件 CLI - 帮助" << std::endl;
    std::cout << std::string(56, '=') << std::endl;
    std::cout << " 缓冲区设置: 1MB 重组缓冲区 | 64KB 接收缓冲区" << std::endl;
    std::cout << std::string(56, '-') << std::endl;
    std::cout << " 命令列表:" << std::endl;
    std::cout << "   status / st   - 显示当前状态" << std::endl;
    std::cout << "   stats        - 显示详细统计" << std::endl;
    std::cout << "   stats_reset   - 重置统计计数器" << std::endl;
    std::cout << "   help  / h   - 显示此帮助信息" << std::endl;
    std::cout << "   logs  / log - 显示最近的日志" << std::endl;
    std::cout << "   clear / cls - 清屏" << std::endl;
    std::cout << "   quit  / q     - 退出程序" << std::endl;
    std::cout << std::string(56, '=') << "\n" << std::endl;
}

void AUVFirmware::printUDPStats() {
    if (!udpReceiver_) {
        std::cout << "UDP 接收器未启动" << std::endl;
        return;
    }

    std::cout << "\n" << std::string(56, '=') << std::endl;
    std::cout << "            UDP 接收器详细统计" << std::endl;
    std::cout << std::string(56, '=') << std::endl;
    std::cout << " 最大接收缓冲区:      " << UDPReceiver::MAX_RECEIVE_BUFFER / 1024 << " KB" << std::endl;
    std::cout << " 最大重组缓冲区:      " << UDPReceiver::MAX_REASSEMBLY_BUFFER / 1024 << " KB" << std::endl;
    std::cout << " 最大单报文长度:      " << UDPReceiver::MAX_SENTENCE_LENGTH / 1024 << " KB" << std::endl;
    std::cout << " 重组超时时间:        " << UDPReceiver::REASSEMBLY_TIMEOUT_MS << " ms" << std::endl;
    std::cout << std::string(56, '-') << std::endl;
    std::cout << " 重组成功报文数:      " << udpReceiver_->getReassembledPackets() << std::endl;
    std::cout << " 丢弃报文数:          " << udpReceiver_->getDiscardedPackets() << std::endl;
    std::cout << std::string(56, '=') << "\n" << std::endl;
}

void AUVFirmware::processCommand(const std::string& command) {
    std::string cmd = command;
    std::transform(cmd.begin(), cmd.end(), cmd.begin(), ::tolower);
    
    if (cmd == "status" || cmd == "st") {
        printStatus();
    } else if (cmd == "stats") {
        printUDPStats();
    } else if (cmd == "stats_reset" || cmd == "reset_stats") {
        if (udpReceiver_) {
            udpReceiver_->resetStatistics();
            std::cout << "统计计数器已重置" << std::endl;
        }
    } else if (cmd == "help" || cmd == "h") {
        printHelp();
    } else if (cmd == "logs" || cmd == "log") {
        std::lock_guard<std::mutex> lock(statusMutex_);
        std::cout << "\n=== 最近日志 ===" << std::endl;
        for (const auto& log : logBuffer_) {
            std::cout << log << std::endl;
        }
        std::cout << "===============\n" << std::endl;
    } else if (cmd == "clear" || cmd == "cls") {
#ifdef _WIN32
        system("cls");
#else
        system("clear");
#endif
    } else if (cmd == "quit" || cmd == "exit" || cmd == "q") {
        running_ = false;
    } else if (!cmd.empty()) {
        std::cout << "未知命令: " << command << " (输入 'help' 查看帮助)" << std::endl;
    }
}

void AUVFirmware::run() {
    running_ = true;
    
    std::cout << "\n" << std::string(50, '=') << std::endl;
    std::cout << "      AUV 底层固件模拟器 v1.0" << std::endl;
    std::cout << std::string(50, '=') << std::endl;
    std::cout << " UDP 监听端口: " << udpPort_ << std::endl;
    std::cout << " 输入 'help' 查看可用命令" << std::endl;
    std::cout << std::string(50, '=') << "\n" << std::endl;

    while (running_) {
        std::cout << "auv_firmware> ";
        std::string command;
        std::getline(std::cin, command);
        
        if (!std::cin) {
            break;
        }
        
        processCommand(command);
    }
    
    std::cout << "\n正在关闭 AUV 固件..." << std::endl;
}

void AUVFirmware::stop() {
    running_ = false;
    if (udpReceiver_) {
        udpReceiver_->stop();
    }
}

} // namespace AUV
