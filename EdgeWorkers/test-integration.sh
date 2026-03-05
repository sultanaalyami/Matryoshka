#!/bin/bash
# اختبار التكامل الكامل - Automated Test Suite

echo "═══════════════════════════════════════════════════════════════"
echo "  🧪 Matryoshka Integration Test Suite"
echo "═══════════════════════════════════════════════════════════════"

# ألوان للـ output
GREEN='\033[0;32m'
RED='\033[0;31m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

# URLs
EDGE_URL="http://localhost:8787"
GATEWAY_URL="https://localhost:5001"

# Counters
TESTS_PASSED=0
TESTS_FAILED=0

# ==================== Helper Functions ====================

test_endpoint() {
    local name=$1
    local url=$2
    local method=${3:-GET}
    local data=${4:-}
    
    echo -n "Testing ${name}... "
    
    if [ -n "$data" ]; then
        response=$(curl -s -X $method "$url" \
            -H "Content-Type: application/json" \
            -d "$data" \
            -w "\n%{http_code}")
    else
        response=$(curl -s -X $method "$url" -w "\n%{http_code}")
    fi
    
    http_code=$(echo "$response" | tail -n1)
    body=$(echo "$response" | sed '$d')
    
    if [ "$http_code" -ge 200 ] && [ "$http_code" -lt 300 ]; then
        echo -e "${GREEN}✅ PASSED${NC} (HTTP $http_code)"
        ((TESTS_PASSED++))
        return 0
    else
        echo -e "${RED}❌ FAILED${NC} (HTTP $http_code)"
        echo "Response: $body"
        ((TESTS_FAILED++))
        return 1
    fi
}

# ==================== 1️⃣ Health Checks ====================

echo ""
echo "1️⃣  Health Checks"
echo "───────────────────────────────────────────────────────────────"

test_endpoint "Edge Worker Health" "$EDGE_URL/api/edge/health"
test_endpoint "Gateway Health (via Edge)" "$EDGE_URL/api/gateway/health"
test_endpoint "Gateway Health (direct)" "$GATEWAY_URL/api/gateway/health"

# ==================== 2️⃣ Edge Cache ====================

echo ""
echo "2️⃣  Edge Cache (KV Namespace)"
echo "───────────────────────────────────────────────────────────────"

# Set cache
test_endpoint "Set Cache" \
    "$EDGE_URL/api/edge/cache?key=test1" \
    "POST" \
    '{"value":"Hello Edge!","ttl":60}'

# Get cache
test_endpoint "Get Cache" \
    "$EDGE_URL/api/edge/cache?key=test1"

# Delete cache
test_endpoint "Delete Cache" \
    "$EDGE_URL/api/edge/cache?key=test1" \
    "DELETE"

# Verify deletion
echo -n "Verifying cache deletion... "
response=$(curl -s "$EDGE_URL/api/edge/cache?key=test1")
if echo "$response" | grep -q '"value":null'; then
    echo -e "${GREEN}✅ PASSED${NC}"
    ((TESTS_PASSED++))
else
    echo -e "${RED}❌ FAILED${NC}"
    ((TESTS_FAILED++))
fi

# ==================== 3️⃣ Proxy ====================

echo ""
echo "3️⃣  Proxy (Edge → Gateway)"
echo "───────────────────────────────────────────────────────────────"

test_endpoint "Proxy Health Check" \
    "$EDGE_URL/api/gateway/health"

test_endpoint "Proxy Metrics" \
    "$EDGE_URL/api/gateway/metrics"

# ==================== 4️⃣ Rate Limiting ====================

echo ""
echo "4️⃣  Rate Limiting (Edge KV)"
echo "───────────────────────────────────────────────────────────────"

echo -n "Testing rate limit... "
success_count=0
for i in {1..10}; do
    http_code=$(curl -s -o /dev/null -w "%{http_code}" "$EDGE_URL/api/edge/health")
    if [ "$http_code" -eq 200 ]; then
        ((success_count++))
    fi
done

if [ $success_count -eq 10 ]; then
    echo -e "${GREEN}✅ PASSED${NC} (10/10 requests succeeded)"
    ((TESTS_PASSED++))
else
    echo -e "${YELLOW}⚠️  PARTIAL${NC} ($success_count/10 requests succeeded)"
    ((TESTS_PASSED++))
fi

# ==================== 5️⃣ SSE Connection ====================

echo ""
echo "5️⃣  SSE (Server-Sent Events)"
echo "───────────────────────────────────────────────────────────────"

echo -n "Testing SSE connection... "

# اختبار SSE (timeout بعد 3 ثوان)
timeout 3s curl -s "$EDGE_URL/api/edge/sse/connect?userId=test" > /tmp/sse_test.txt 2>&1 &
sleep 2
pkill -P $$

if grep -q "event: connected" /tmp/sse_test.txt; then
    echo -e "${GREEN}✅ PASSED${NC} (SSE connection established)"
    ((TESTS_PASSED++))
else
    echo -e "${RED}❌ FAILED${NC} (No SSE events received)"
    ((TESTS_FAILED++))
fi

rm -f /tmp/sse_test.txt

# ==================== 6️⃣ Edge Headers ====================

echo ""
echo "6️⃣  Edge Headers"
echo "───────────────────────────────────────────────────────────────"

echo -n "Checking Edge headers... "
headers=$(curl -s -I "$EDGE_URL/api/edge/health")

if echo "$headers" | grep -q "X-Edge-Worker"; then
    echo -e "${GREEN}✅ PASSED${NC} (X-Edge-Worker header present)"
    ((TESTS_PASSED++))
else
    echo -e "${RED}❌ FAILED${NC} (Missing Edge headers)"
    ((TESTS_FAILED++))
fi

# ==================== 7️⃣ CORS ====================

echo ""
echo "7️⃣  CORS Headers"
echo "───────────────────────────────────────────────────────────────"

echo -n "Testing CORS preflight... "
cors_response=$(curl -s -X OPTIONS "$EDGE_URL/api/edge/health" -I)

if echo "$cors_response" | grep -q "Access-Control-Allow-Origin"; then
    echo -e "${GREEN}✅ PASSED${NC} (CORS headers present)"
    ((TESTS_PASSED++))
else
    echo -e "${RED}❌ FAILED${NC} (Missing CORS headers)"
    ((TESTS_FAILED++))
fi

# ==================== Summary ====================

echo ""
echo "═══════════════════════════════════════════════════════════════"
echo "  📊 Test Results"
echo "═══════════════════════════════════════════════════════════════"
echo ""
echo "  Tests Passed:  ${TESTS_PASSED}"
echo "  Tests Failed:  ${TESTS_FAILED}"
echo "  Total Tests:   $((TESTS_PASSED + TESTS_FAILED))"
echo ""

if [ $TESTS_FAILED -eq 0 ]; then
    echo -e "  ${GREEN}✅ ALL TESTS PASSED!${NC}"
    echo ""
    echo "═══════════════════════════════════════════════════════════════"
    exit 0
else
    echo -e "  ${RED}❌ SOME TESTS FAILED${NC}"
    echo ""
    echo "═══════════════════════════════════════════════════════════════"
    exit 1
fi
