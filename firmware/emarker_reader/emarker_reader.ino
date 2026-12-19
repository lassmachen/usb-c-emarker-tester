// LM USB-C Tester – E-Marker reader firmware for the WCH CH32X035
// SPDX-License-Identifier: MIT
//
// Reads the e-marker chip of a USB-C cable (USB PD "Discover Identity" on SOP')
// and prints the raw VDOs over USB CDC.
//
// Output (115200 baud, one line per second):
//   READY                         after start-up
//   EM;NONE                       no e-marker answered
//   EM;<VDO0>;<VDO1>;...;<VDOn>   8-digit hex VDOs of the cable's answer
//
// Arduino IDE: board "CH32X035 EVT", Tools -> USB support -> "USB CDC Serial"
// Wiring: see hardware/wiring.md

#define Out Serial

#ifndef AFIO_CTLR_USBPD_PHY_V33
#define AFIO_CTLR_USBPD_PHY_V33  0x00000100
#endif
#ifndef AFIO_CTLR_USBPD_IN_HVT
#define AFIO_CTLR_USBPD_IN_HVT   0x00000200
#endif

// USBPD register bits (from WCH ch32x035_usbpd.h)
#define P_DMA_EN     (1 << 3)
#define P_ALL_CLR    (1 << 1)
#define P_TX_EN      (1 << 0)
#define P_BMC_START  (1 << 1)
#define P_IF_RX_ACT  (1 << 5)
#define P_IF_TX_END  (1 << 7)
#define P_ALL_FLAGS  0xFC
#define P_CC_PU_330  (1 << 2)               // Rp 330 uA (source)
#define P_CC_LVE     (1 << 4)
#define P_CC_CMP_66  (5 << 5)
#define P_SOP1       ((1 << 4) | (1 << 6))  // SOP' = talk to the cable plug
#define P_TMR_TX     79                     // @ 48 MHz
#define P_TMR_RX     119

#define STATUS_LED   PA0

__attribute__((aligned(4))) uint8_t rxBuf[34];
__attribute__((aligned(4))) uint8_t txBuf[34];
uint8_t msgId = 0;

void rxMode() {
  USBPD->CONFIG |= P_ALL_CLR;
  USBPD->CONFIG &= ~P_ALL_CLR;
  USBPD->CONFIG |= P_DMA_EN;
  USBPD->DMA = (uint16_t)(uint32_t)rxBuf;
  USBPD->CONTROL &= ~P_TX_EN;
  USBPD->BMC_CLK_CNT = P_TMR_RX;
  USBPD->CONTROL |= P_BMC_START;
}

void sendSop1(uint8_t len) {
  USBPD->PORT_CC1 |= P_CC_LVE;
  USBPD->BMC_CLK_CNT = P_TMR_TX;
  USBPD->DMA = (uint16_t)(uint32_t)txBuf;
  USBPD->TX_SEL = P_SOP1;
  USBPD->BMC_TX_SZ = len;
  USBPD->CONTROL |= P_TX_EN;
  USBPD->STATUS &= 0;
  USBPD->CONTROL |= P_BMC_START;
  while (!(USBPD->STATUS & P_IF_TX_END));
  USBPD->STATUS |= P_IF_TX_END;
  USBPD->PORT_CC1 &= ~P_CC_LVE;
  rxMode();
}

void pdInit() {
  RCC_APB2PeriphClockCmd(RCC_APB2Periph_GPIOC | RCC_APB2Periph_AFIO, ENABLE);
  RCC_AHBPeriphClockCmd(RCC_AHBPeriph_USBPD, ENABLE);
  GPIO_InitTypeDef g = {0};
  g.GPIO_Pin = GPIO_Pin_14 | GPIO_Pin_15;
  g.GPIO_Mode = GPIO_Mode_IN_FLOATING;
  g.GPIO_Speed = GPIO_Speed_50MHz;
  GPIO_Init(GPIOC, &g);
  AFIO->CTLR |= AFIO_CTLR_USBPD_IN_HVT | AFIO_CTLR_USBPD_PHY_V33;
  USBPD->CONFIG = P_DMA_EN;                    // CC_SEL = 0 -> PC14 (CC1)
  USBPD->STATUS = P_ALL_FLAGS;
  USBPD->PORT_CC1 = P_CC_CMP_66 | P_CC_PU_330;
  USBPD->PORT_CC2 = 0;
  rxMode();
}

// Sends Discover Identity to SOP' and waits for the cable's answer.
bool discover(uint32_t *vdo, uint8_t *count) {
  // Header: Vendor Defined, spec rev 3.0, 1 data object
  uint16_t hdr = 0x0F | (2 << 6) | ((msgId & 7) << 9) | (1 << 12);
  uint32_t vdm = 0xFF00A001;                   // SVID 0xFF00, Discover Identity
  txBuf[0] = hdr; txBuf[1] = hdr >> 8;
  memcpy(&txBuf[2], &vdm, 4);
  sendSop1(6);
  msgId = (msgId + 1) & 7;

  uint32_t t0 = millis();
  while (millis() - t0 < 60) {
    if (!(USBPD->STATUS & P_IF_RX_ACT)) continue;
    uint8_t sop = USBPD->STATUS & 0x03;
    uint16_t n = USBPD->BMC_BYTE_CNT;
    USBPD->STATUS |= P_IF_RX_ACT;
    uint8_t buf[34];
    memcpy(buf, rxBuf, n > 34 ? 34 : n);
    if (sop != 2 || n < 6) { rxMode(); continue; }

    uint16_t h = buf[0] | (buf[1] << 8);
    uint8_t type = h & 0x1F, ndo = (h >> 12) & 7;
    if (ndo == 0) { rxMode(); continue; }      // GoodCRC from the cable

    uint16_t ack = 0x01 | (h & 0x00C0) | (h & 0x0E00);  // our GoodCRC
    txBuf[0] = ack; txBuf[1] = ack >> 8;
    sendSop1(2);

    if (type != 0x0F) continue;
    *count = ndo;
    memcpy(vdo, &buf[2], ndo * 4);
    return true;
  }
  return false;
}

void printRaw(uint32_t *v, uint8_t n) {
  Out.print("EM");
  for (uint8_t i = 0; i < n; i++) {
    char b[10];
    snprintf(b, sizeof(b), ";%08lX", (unsigned long)v[i]);
    Out.print(b);
  }
  Out.println();
}

void setup() {
  Out.begin(115200);
  delay(1500);                 // give the host time to enumerate the COM port
  pinMode(STATUS_LED, OUTPUT);
  pdInit();                    // after USB init so nothing overwrites AFIO
  Out.println("READY");
}

void loop() {
  uint32_t vdo[7];
  uint8_t n = 0;
  if (discover(vdo, &n)) {
    printRaw(vdo, n);
    digitalWrite(STATUS_LED, HIGH);
  } else {
    Out.println("EM;NONE");
    digitalWrite(STATUS_LED, LOW);
  }
  delay(1000);
}
