-- Ejerce: acumulador con entrada integer range -128 to 127 y registro integer range -2048 to 2047 con saturacion (enteros con signo de anchos distintos).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity iw_sat_accum is
  port (
    clk : in  std_logic;
    rst : in  std_logic;
    en  : in  std_logic;
    din : in  integer range -128 to 127;
    acc : out integer range -2048 to 2047;
    sat : out std_logic
  );
end entity iw_sat_accum;

architecture rtl of iw_sat_accum is
  signal a : integer range -2048 to 2047 := 0;
begin
  process (clk)
    variable next_v : integer range -2176 to 2174;
  begin
    if rising_edge(clk) then
      if rst = '1' then
        a   <= 0;
        sat <= '0';
      elsif en = '1' then
        next_v := a + din;
        if next_v > 2047 then
          a   <= 2047;
          sat <= '1';
        elsif next_v < -2048 then
          a   <= -2048;
          sat <= '1';
        else
          a   <= next_v;
          sat <= '0';
        end if;
      end if;
    end if;
  end process;

  acc <= a;
end architecture rtl;
