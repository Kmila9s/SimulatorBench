-- Ejerce: puertos natural range 0 to 1023 e integer range 0 to 3; comparaciones (<, =) y restas entre enteros acotados.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity iw_level_meter is
  port (
    sample  : in  natural range 0 to 1023;
    th_low  : in  natural range 0 to 1023;
    th_high : in  natural range 0 to 1023;
    level   : out integer range 0 to 3;
    margin  : out natural range 0 to 1023
  );
end entity iw_level_meter;

architecture rtl of iw_level_meter is
begin
  process (all)
  begin
    if sample < th_low then
      level  <= 0;
      margin <= th_low - sample;
    elsif sample < th_high then
      level  <= 1;
      margin <= th_high - sample;
    elsif sample = 1023 then
      level  <= 3;
      margin <= 0;
    else
      level  <= 2;
      margin <= sample - th_high;
    end if;
  end process;
end architecture rtl;
