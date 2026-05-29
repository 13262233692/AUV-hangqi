cmake_minimum_required(VERSION 3.15)
project(AUV_Firmware LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

if(APPLE)
    find_library(CORE_FOUNDATION CoreFoundation)
    find_library(SECURITY Security)
endif()

include_directories(${CMAKE_SOURCE_DIR}/include)

set(SOURCES
    src/main.cpp
    src/nmea_parser.cpp
    src/udp_receiver.cpp
    src/auv_firmware.cpp
)

set(HEADERS
    include/nmea_parser.h
    include/udp_receiver.h
    include/auv_firmware.h
)

add_executable(auv_firmware ${SOURCES} ${HEADERS})

if(WIN32)
    target_link_libraries(auv_firmware ws2_32)
endif()

if(APPLE)
    target_link_libraries(auv_firmware ${CORE_FOUNDATION} ${SECURITY})
endif()
