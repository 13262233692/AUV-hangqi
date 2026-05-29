#ifndef AUV_FIRMWARE_H
#define AUV_FIRMWARE_H

#include "nmea_parser.h"
#include "udp_receiver.h"
#include <memory>
#include <mutex>
#include <atomic>
#include <chrono>
#include <deque>

namespace AUV {

struct AUVStatus {
    double currentDepth;
    double latitude;
    double longitude;
    std::string lastUpdateTime;
    uint64_t packetsReceived;
    uint64_t validPackets;
    uint64_t invalidPackets;
    uint64_t reassembledPackets;
    uint64_t discardedPackets;
    uint64_t bufferOverflows;

    double waterDensity;
    double densityAnomaly;
    double waterTemperature;
    double temperatureAnomaly;
    double waterSalinity;
    double buoyancyForce;
    double ballastAdjustment;
    double performanceFactor;
    bool inPlume;
    bool emergencyAscent;
};

class AUVFirmware {
public:
    AUVFirmware(int udpPort = 8888);
    ~AUVFirmware();

    bool initialize();
    void run();
    void stop();
    void printStatus();
    void printHelp();
    void printUDPStats();
    void processCommand(const std::string& command);

private:
    void onDataReceived(const std::string& data);
    void processNMEASentence(const std::string& sentence);
    void logMessage(const std::string& level, const std::string& message);
    std::string getCurrentTimestamp();

    std::unique_ptr<UDPReceiver> udpReceiver_;
    std::unique_ptr<NMEAParser> nmeaParser_;
    
    AUVStatus status_;
    std::mutex statusMutex_;
    std::atomic<bool> running_;
    
    int udpPort_;
    
    std::deque<std::string> logBuffer_;
    static const size_t MAX_LOG_BUFFER = 100;
};

} // namespace AUV

#endif // AUV_FIRMWARE_H
