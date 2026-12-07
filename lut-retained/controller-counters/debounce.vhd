-- Ejerce: antirrebote con sincronizador de 2 flip-flops, contador de estabilidad integer range 0 to N-1 y pulso al presionar.
library ieee;
use ieee.std_logic_1164.all;

entity cc_debounce is
  generic (
    N : positive := 1000
  );
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    btn     : in  std_logic;
    clean   : out std_logic;
    pressed : out std_logic
  );
end entity cc_debounce;

architecture rtl of cc_debounce is
  signal sync0, sync1 : std_logic := '0';
  signal stable       : std_logic := '0';
  signal cnt          : integer range 0 to N - 1 := 0;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      sync0   <= btn;
      sync1   <= sync0;
      pressed <= '0';
      if rst = '1' then
        stable <= '0';
        cnt    <= 0;
      elsif sync1 = stable then
        cnt <= 0;
      elsif cnt = N - 1 then
        stable  <= sync1;
        cnt     <= 0;
        pressed <= sync1;
      else
        cnt <= cnt + 1;
      end if;
    end if;
  end process;

  clean <= stable;
end architecture rtl;
