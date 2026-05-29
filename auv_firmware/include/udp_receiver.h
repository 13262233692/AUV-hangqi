#ifndef UDP_RECEIVER_H
#define UDP_RECEIVER_H

#include <string>
#include <functional>
#include <thread>
#include <atomic>
#include <vector>
#include <mutex>
#include <cstddef>
#include <chrono>

#ifdef _WIN32
#include <winsock2.h>
#else
#include <sys/socket.h>
#include <netinet/in.h>
#include <arpa/inet.h>
#include <unistd.h>
#endif

namespace AUV {

using DataCallback = std::function<void(const std::string&)>;

class UDPReceiver {
public:
    static const size_t MAX_RECEIVE_BUFFER = 65536;
    static const size_t MAX_REASSEMBLY_BUFFER = 1048576;
    static const size_t MAX_SENTENCE_LENGTH = 65535;
    static const int REASSEMBLY_TIMEOUT_MS = 1000;

    UDPReceiver(int port, DataCallback callback);
    ~UDPReceiver();

    bool start();
    void stop();
    bool isRunning() const;

    size_t getDiscardedPackets() const { return discardedPackets_.load(); }
    size_t getReassembledPackets() const { return reassembledPackets_.load(); }
    void resetStatistics();

private:
    void receiveLoop();
    void cleanup();
    void processReassemblyBuffer();
    void clearExpiredData();

    int port_;
    DataCallback callback_;
    std::atomic<bool> running_;
    std::thread receiveThread_;

#ifdef _WIN32
    SOCKET socket_;
    WSADATA wsaData_;
#else
    int socket_;
#endif

    struct sockaddr_in serverAddr_;

    std::vector<char> reassemblyBuffer_;
    size_t reassemblyOffset_;
    std::mutex reassemblyMutex_;
    std::chrono::steady_clock::time_point lastDataTime_;

    std::atomic<size_t> discardedPackets_;
    std::atomic<size_t> reassembledPackets_;
    std::atomic<size_t> bufferOverflows_;
};

} // namespace AUV

#endif // UDP_RECEIVER_H
