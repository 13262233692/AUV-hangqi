#ifndef NMEA_PARSER_H
#define NMEA_PARSER_H

#include <string>
#include <vector>
#include <cstdint>

namespace AUV {

struct SonarData {
    std::string talkerId;
    std::string messageType;
    double depthMeters;
    double depthFeet;
    double depthFathoms;
    std::string timestamp;
    bool isValid;
};

struct PositionData {
    double latitude;
    double longitude;
    std::string latDirection;
    std::string lonDirection;
    std::string timestamp;
    bool isValid;
};

struct BuoyancyData {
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
    bool isValid;
};

class NMEAParser {
public:
    NMEAParser();
    ~NMEAParser() = default;

    bool validateChecksum(const std::string& sentence);
    SonarData parseDBT(const std::string& sentence);
    SonarData parseDPT(const std::string& sentence);
    PositionData parseGGA(const std::string& sentence);
    BuoyancyData parseXDR(const std::string& sentence);
    
    std::vector<std::string> splitFields(const std::string& sentence);
    std::string getMessageType(const std::string& sentence);

private:
    uint8_t calculateChecksum(const std::string& sentence);
    double convertNMEACoordinate(double nmeaCoord, const std::string& direction);
};

} // namespace AUV

#endif // NMEA_PARSER_H
