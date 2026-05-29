#include "nmea_parser.h"
#include <sstream>
#include <algorithm>
#include <iomanip>
#include <cmath>

namespace AUV {

NMEAParser::NMEAParser() {}

uint8_t NMEAParser::calculateChecksum(const std::string& sentence) {
    uint8_t checksum = 0;
    size_t start = (sentence[0] == '$') ? 1 : 0;
    size_t end = sentence.find('*');
    if (end == std::string::npos) {
        end = sentence.length();
    }
    
    for (size_t i = start; i < end; ++i) {
        checksum ^= static_cast<uint8_t>(sentence[i]);
    }
    return checksum;
}

bool NMEAParser::validateChecksum(const std::string& sentence) {
    size_t asteriskPos = sentence.find('*');
    if (asteriskPos == std::string::npos || asteriskPos + 3 > sentence.length()) {
        return false;
    }

    std::string checksumStr = sentence.substr(asteriskPos + 1, 2);
    uint8_t expectedChecksum = 0;
    
    try {
        expectedChecksum = static_cast<uint8_t>(std::stoi(checksumStr, nullptr, 16));
    } catch (...) {
        return false;
    }

    uint8_t calculatedChecksum = calculateChecksum(sentence);
    return calculatedChecksum == expectedChecksum;
}

std::vector<std::string> NMEAParser::splitFields(const std::string& sentence) {
    std::vector<std::string> fields;
    std::stringstream ss(sentence);
    std::string field;
    
    size_t endPos = sentence.find('*');
    std::string cleanSentence = sentence.substr(0, endPos);
    
    std::stringstream cleanSS(cleanSentence);
    
    while (std::getline(cleanSS, field, ',')) {
        fields.push_back(field);
    }
    
    return fields;
}

std::string NMEAParser::getMessageType(const std::string& sentence) {
    if (sentence.length() < 6 || sentence[0] != '$') {
        return "";
    }
    return sentence.substr(3, 3);
}

SonarData NMEAParser::parseDBT(const std::string& sentence) {
    SonarData data{};
    data.isValid = false;

    if (!validateChecksum(sentence)) {
        return data;
    }

    std::vector<std::string> fields = splitFields(sentence);
    
    if (fields.size() < 7) {
        return data;
    }

    try {
        data.talkerId = fields[0].substr(1, 2);
        data.messageType = "DBT";
        
        if (!fields[1].empty()) {
            data.depthFeet = std::stod(fields[1]);
        }
        if (!fields[3].empty()) {
            data.depthMeters = std::stod(fields[3]);
        }
        if (!fields[5].empty()) {
            data.depthFathoms = std::stod(fields[5]);
        }
        
        data.isValid = true;
    } catch (...) {
        data.isValid = false;
    }

    return data;
}

SonarData NMEAParser::parseDPT(const std::string& sentence) {
    SonarData data{};
    data.isValid = false;

    if (!validateChecksum(sentence)) {
        return data;
    }

    std::vector<std::string> fields = splitFields(sentence);
    
    if (fields.size() < 3) {
        return data;
    }

    try {
        data.talkerId = fields[0].substr(1, 2);
        data.messageType = "DPT";
        
        if (!fields[1].empty()) {
            data.depthMeters = std::stod(fields[1]);
        }
        
        data.depthFeet = data.depthMeters * 3.28084;
        data.depthFathoms = data.depthMeters * 0.546807;
        data.isValid = true;
    } catch (...) {
        data.isValid = false;
    }

    return data;
}

double NMEAParser::convertNMEACoordinate(double nmeaCoord, const std::string& direction) {
    double degrees = std::floor(nmeaCoord / 100.0);
    double minutes = nmeaCoord - degrees * 100.0;
    double decimal = degrees + minutes / 60.0;
    
    if (direction == "S" || direction == "W") {
        decimal = -decimal;
    }
    
    return decimal;
}

PositionData NMEAParser::parseGGA(const std::string& sentence) {
    PositionData data{};
    data.isValid = false;

    if (!validateChecksum(sentence)) {
        return data;
    }

    std::vector<std::string> fields = splitFields(sentence);
    
    if (fields.size() < 15) {
        return data;
    }

    try {
        data.timestamp = fields[1];
        
        if (!fields[2].empty() && !fields[3].empty()) {
            double latNMEA = std::stod(fields[2]);
            data.latitude = convertNMEACoordinate(latNMEA, fields[3]);
            data.latDirection = fields[3];
        }
        
        if (!fields[4].empty() && !fields[5].empty()) {
            double lonNMEA = std::stod(fields[4]);
            data.longitude = convertNMEACoordinate(lonNMEA, fields[5]);
            data.lonDirection = fields[5];
        }
        
        data.isValid = true;
    } catch (...) {
        data.isValid = false;
    }

    return data;
}

BuoyancyData NMEAParser::parseXDR(const std::string& sentence) {
    BuoyancyData data{};
    data.isValid = false;
    data.waterDensity = 1027.9;
    data.densityAnomaly = 0;
    data.waterTemperature = 2.0;
    data.temperatureAnomaly = 0;
    data.waterSalinity = 35.0;
    data.buoyancyForce = 0;
    data.ballastAdjustment = 0;
    data.performanceFactor = 1.0;
    data.inPlume = false;
    data.emergencyAscent = false;

    if (!validateChecksum(sentence)) {
        return data;
    }

    std::vector<std::string> fields = splitFields(sentence);

    if (fields.size() < 22) {
        return data;
    }

    try {
        if (!fields[2].empty()) data.waterDensity = std::stod(fields[2]);
        if (!fields[5].empty()) data.densityAnomaly = std::stod(fields[5]);
        if (!fields[8].empty()) data.waterTemperature = std::stod(fields[8]);
        if (!fields[11].empty()) data.temperatureAnomaly = std::stod(fields[11]);
        if (!fields[14].empty()) data.waterSalinity = std::stod(fields[14]);
        if (!fields[17].empty()) data.buoyancyForce = std::stod(fields[17]);
        if (!fields[20].empty()) data.ballastAdjustment = std::stod(fields[20]);

        data.isValid = true;
    } catch (...) {
        data.isValid = false;
    }

    return data;
}

} // namespace AUV
