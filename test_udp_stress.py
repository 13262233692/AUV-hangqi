#!/usr/bin/env python3
import socket
import time
import sys

TARGET_IP = "127.0.0.1"
TARGET_PORT = 8888

def send_udp_packet(data):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.sendto(data.encode(), (TARGET_IP, TARGET_PORT))
    sock.close()

def test_large_packet():
    print("=== Test 1: Large NMEA packet (simulating fragmented sonar data) ===")
    
    large_sentence = "$SDDBT,100.5,f,30.63,M,16.75,F"
    for i in range(1000):
        large_sentence += f",{i}"
    
    checksum = 0
    for c in large_sentence[1:]:
        checksum ^= ord(c)
    large_sentence += f"*{checksum:02X}\r\n"
    
    print(f"Packet size: {len(large_sentence)} bytes")
    send_udp_packet(large_sentence)
    print("Sent large packet\n")

def test_fragmented_packets():
    print("=== Test 2: Fragmented packets (simulating IP fragmentation) ===")
    
    base_sentence = "$SDDBT,50.25,f,15.32,M,8.38,F*1A\r\n"
    large_data = base_sentence * 500
    
    chunk_size = 1024
    for i in range(0, len(large_data), chunk_size):
        chunk = large_data[i:i+chunk_size]
        send_udp_packet(chunk)
        print(f"Sent chunk {i//chunk_size + 1}: {len(chunk)} bytes")
        time.sleep(0.01)
    
    print(f"Total data sent: {len(large_data)} bytes in { (len(large_data) + chunk_size - 1) // chunk_size } chunks\n")

def test_overflow_protection():
    print("=== Test 3: Overflow protection (sending more than 1MB) ===")
    
    big_data = ""
    for i in range(20000):
        big_data += f"$SDDBT,{i}.0,f,{i/3.28:.2f},M,{i/6:.2f},F*00\r\n"
    
    print(f"Total test data: {len(big_data)/1024/1024:.2f} MB")
    
    chunk_size = 8192
    for i in range(0, len(big_data), chunk_size):
        chunk = big_data[i:i+chunk_size]
        send_udp_packet(chunk)
        if (i//chunk_size) % 100 == 0:
            print(f"Sent chunk {i//chunk_size}, total: {i/1024:.1f} KB")
    
    print("Overflow test completed\n")

def test_normal_traffic():
    print("=== Test 4: Normal NMEA traffic ===")
    sentences = [
        "$SDDBT,49.21,f,15.00,M,8.20,F*2C\r\n",
        "$SDDPT,15.00,0.0*2A\r\n",
        "$GPGGA,123456.78,3113.8240,N,12128.4220,E,1,08,1.0,10.0,M,0.0,M,,*5F\r\n",
        "$HEHDT,90.0,T*1D\r\n"
    ]
    
    for i, s in enumerate(sentences * 10):
        send_udp_packet(s)
        time.sleep(0.05)
        if (i+1) % 10 == 0:
            print(f"Sent {i+1} normal packets")
    
    print("Normal traffic test completed\n")

def test_malformed_packets():
    print("=== Test 5: Malformed packets (boundary checks) ===")
    
    malformed = [
        "$" * 10000 + "\r\n",
        "\x00" * 65535,
        "A" * 100000,
        "$SDDBT,10,f,3,M,1,F",
        "$" + "\n" * 1000,
    ]
    
    for i, data in enumerate(malformed):
        print(f"Sending malformed packet {i+1}: {len(data)} bytes")
        send_udp_packet(data)
        time.sleep(0.1)
    
    print("Malformed packets test completed\n")

if __name__ == "__main__":
    print("=" * 60)
    print("AUV Firmware UDP Stress Test")
    print("=" * 60)
    print(f"Target: {TARGET_IP}:{TARGET_PORT}")
    print()
    
    try:
        test_normal_traffic()
        time.sleep(0.5)
        
        test_large_packet()
        time.sleep(0.5)
        
        test_fragmented_packets()
        time.sleep(0.5)
        
        test_malformed_packets()
        time.sleep(0.5)
        
        test_overflow_protection()
        
        print("=" * 60)
        print("All tests completed!")
        print("Check the AUV firmware terminal for results.")
        print("=" * 60)
        
    except KeyboardInterrupt:
        print("\nTest interrupted")
    except Exception as e:
        print(f"Error: {e}")
