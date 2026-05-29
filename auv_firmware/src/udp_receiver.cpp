#include "udp_receiver.h"
#include <iostream>
#include <cstring>
#include <algorithm>

namespace AUV {

UDPReceiver::UDPReceiver(int port, DataCallback callback)
    : port_(port), callback_(std::move(callback)), running_(false)
    , reassemblyOffset_(0)
    , discardedPackets_(0), reassembledPackets_(0), bufferOverflows_(0)
#ifdef _WIN32
    , socket_(INVALID_SOCKET)
#else
    , socket_(-1)
#endif
{
    reassemblyBuffer_.resize(MAX_REASSEMBLY_BUFFER);
}

UDPReceiver::~UDPReceiver() {
    stop();
}

bool UDPReceiver::start() {
    if (running_) {
        return true;
    }

    reassemblyOffset_ = 0;
    discardedPackets_ = 0;
    reassembledPackets_ = 0;
    bufferOverflows_ = 0;
    lastDataTime_ = std::chrono::steady_clock::now();

#ifdef _WIN32
    if (WSAStartup(MAKEWORD(2, 2), &wsaData_) != 0) {
        std::cerr << "WSAStartup failed" << std::endl;
        return false;
    }
#endif

    socket_ = socket(AF_INET, SOCK_DGRAM, 0);
#ifdef _WIN32
    if (socket_ == INVALID_SOCKET) {
#else
    if (socket_ < 0) {
#endif
        std::cerr << "Failed to create socket" << std::endl;
        cleanup();
        return false;
    }

    int bufferSize = static_cast<int>(MAX_RECEIVE_BUFFER * 4);
    setsockopt(socket_, SOL_SOCKET, SO_RCVBUF,
               reinterpret_cast<const char*>(&bufferSize), sizeof(bufferSize));

    std::memset(&serverAddr_, 0, sizeof(serverAddr_));
    serverAddr_.sin_family = AF_INET;
    serverAddr_.sin_addr.s_addr = htonl(INADDR_ANY);
    serverAddr_.sin_port = htons(port_);

    if (bind(socket_, (struct sockaddr*)&serverAddr_, sizeof(serverAddr_)) < 0) {
        std::cerr << "Failed to bind socket to port " << port_ << std::endl;
        cleanup();
        return false;
    }

    running_ = true;
    receiveThread_ = std::thread(&UDPReceiver::receiveLoop, this);

    std::cout << "[UDP Receiver started on port " << port_ 
              << " (max buffer: " << MAX_REASSEMBLY_BUFFER / 1024 << "KB)" << std::endl;
    return true;
}

void UDPReceiver::receiveLoop() {
    std::vector<char> receiveBuffer(MAX_RECEIVE_BUFFER);
    struct sockaddr_in clientAddr;
    socklen_t clientLen = sizeof(clientAddr);

    while (running_) {
#ifdef _WIN32
        int bytesReceived = recvfrom(socket_, receiveBuffer.data(), 
            static_cast<int>(MAX_RECEIVE_BUFFER), 0,
            (struct sockaddr*)&clientAddr, &clientLen);
#else
        ssize_t bytesReceived = recvfrom(socket_, receiveBuffer.data(), 
            MAX_RECEIVE_BUFFER, 0,
            (struct sockaddr*)&clientAddr, &clientLen);
#endif

        if (bytesReceived > 0) {
            std::lock_guard<std::mutex> lock(reassemblyMutex_);
            
            lastDataTime_ = std::chrono::steady_clock::now();

            size_t bytesToCopy = static_cast<size_t>(bytesReceived);
            size_t availableSpace = MAX_REASSEMBLY_BUFFER - reassemblyOffset_;

            if (bytesToCopy > availableSpace) {
                bufferOverflows_++;
                discardedPackets_++;
                
                if (reassemblyOffset_ > 0) {
                    std::cerr << "[UDP WARNING] Buffer overflow detected! "
                              << "Discarding " << reassemblyOffset_ 
                              << " bytes of incomplete data. Overflow count: " 
                              << bufferOverflows_.load() << std::endl;
                }
                
                reassemblyOffset_ = 0;
                continue;
            }

            std::memcpy(reassemblyBuffer_.data() + reassemblyOffset_, 
                       receiveBuffer.data(), bytesToCopy);
            reassemblyOffset_ += bytesToCopy;

            processReassemblyBuffer();
        } else if (bytesReceived == 0) {
            continue;
        } else {
            if (running_) {
                std::cerr << "[UDP Receiver] recvfrom error" << std::endl;
            }
        }

        clearExpiredData();
    }
}

void UDPReceiver::processReassemblyBuffer() {
    if (reassemblyOffset_ == 0) {
        return;
    }

    size_t currentPos = 0;
    size_t lastValidEnd = 0;

    while (currentPos < reassemblyOffset_) {
        size_t sentenceStart = std::string::npos;
        for (size_t i = currentPos; i < reassemblyOffset_; i++) {
            if (reassemblyBuffer_[i] == '$') {
                sentenceStart = i;
                break;
            }
        }

        if (sentenceStart == std::string::npos) {
            currentPos = reassemblyOffset_;
            break;
        }

        size_t sentenceEnd = std::string::npos;
        for (size_t i = sentenceStart; i < reassemblyOffset_; i++) {
            if (reassemblyBuffer_[i] == '\n') {
                sentenceEnd = i;
                break;
            }
        }

        if (sentenceEnd == std::string::npos) {
            size_t sentenceLength = reassemblyOffset_ - sentenceStart;
            if (sentenceLength > MAX_SENTENCE_LENGTH) {
                std::cerr << "[UDP WARNING] Sentence too long (" 
                          << sentenceLength << " bytes > " << MAX_SENTENCE_LENGTH 
                          << "), discarding" << std::endl;
                discardedPackets_++;
                currentPos = reassemblyOffset_;
                reassemblyOffset_ = 0;
                lastValidEnd = 0;
            }
            break;
        }

        size_t sentenceLength = sentenceEnd - sentenceStart;
        
        if (sentenceLength > MAX_SENTENCE_LENGTH) {
            std::cerr << "[UDP WARNING] Sentence exceeds max length (" 
                      << sentenceLength << " bytes), skipping" << std::endl;
            discardedPackets_++;
            currentPos = sentenceEnd + 1;
            continue;
        }

        std::string sentence(reassemblyBuffer_.data() + sentenceStart, sentenceLength);
        
        if (!sentence.empty() && sentence.back() == '\r') {
            sentence.pop_back();
        }

        if (!sentence.empty() && sentence.front() == '$') {
            try {
                callback_(sentence);
                reassembledPackets_++;
            } catch (const std::exception& e) {
                std::cerr << "[UDP ERROR] Exception in callback: " << e.what() << std::endl;
            } catch (...) {
                std::cerr << "[UDP ERROR] Unknown exception in callback" << std::endl;
            }
        }

        lastValidEnd = sentenceEnd + 1;
        currentPos = sentenceEnd + 1;
    }

    if (lastValidEnd > 0 && lastValidEnd < reassemblyOffset_) {
        size_t remaining = reassemblyOffset_ - lastValidEnd;
        if (remaining > 0) {
            std::memmove(reassemblyBuffer_.data(), 
                        reassemblyBuffer_.data() + lastValidEnd, 
                        remaining);
        }
        reassemblyOffset_ = remaining;
    } else if (lastValidEnd == reassemblyOffset_) {
        reassemblyOffset_ = 0;
    }
}

void UDPReceiver::clearExpiredData() {
    auto now = std::chrono::steady_clock::now();
    auto elapsed = std::chrono::duration_cast<std::chrono::milliseconds>(now - lastDataTime_);

    if (elapsed.count() > REASSEMBLY_TIMEOUT_MS && reassemblyOffset_ > 0) {
        std::cerr << "[UDP] Reassembly timeout after " << elapsed.count() 
                  << "ms, discarding " << reassemblyOffset_ 
                  << " bytes of incomplete data" << std::endl;
        discardedPackets_++;
        reassemblyOffset_ = 0;
    }
}

void UDPReceiver::stop() {
    running_ = false;

    if (receiveThread_.joinable()) {
        receiveThread_.join();
    }

    {
        std::lock_guard<std::mutex> lock(reassemblyMutex_);
        if (reassemblyOffset_ > 0) {
            std::cout << "[UDP] Discarding " << reassemblyOffset_ 
                      << " bytes of unprocessed data on shutdown" << std::endl;
        }
        reassemblyOffset_ = 0;
    }

    cleanup();
}

void UDPReceiver::cleanup() {
#ifdef _WIN32
    if (socket_ != INVALID_SOCKET) {
        closesocket(socket_);
        socket_ = INVALID_SOCKET;
    }
    WSACleanup();
#else
    if (socket_ >= 0) {
        close(socket_);
        socket_ = -1;
    }
#endif
}

bool UDPReceiver::isRunning() const {
    return running_;
}

void UDPReceiver::resetStatistics() {
    discardedPackets_ = 0;
    reassembledPackets_ = 0;
    bufferOverflows_ = 0;
}

} // namespace AUV
