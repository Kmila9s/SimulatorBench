-- Ejerce: decodificador hexadecimal a 7 segmentos (gfedcba, activo en alto) con case, when others y blanking.
library ieee;
use ieee.std_logic_1164.all;

entity dc_hex7seg is
  port (
    hex   : in  std_logic_vector(3 downto 0);
    blank : in  std_logic;
    seg   : out std_logic_vector(6 downto 0)
  );
end entity dc_hex7seg;

architecture rtl of dc_hex7seg is
  signal raw : std_logic_vector(6 downto 0);
begin
  process (all)
  begin
    case hex is
      when x"0"   => raw <= "0111111";
      when x"1"   => raw <= "0000110";
      when x"2"   => raw <= "1011011";
      when x"3"   => raw <= "1001111";
      when x"4"   => raw <= "1100110";
      when x"5"   => raw <= "1101101";
      when x"6"   => raw <= "1111101";
      when x"7"   => raw <= "0000111";
      when x"8"   => raw <= "1111111";
      when x"9"   => raw <= "1101111";
      when x"A"   => raw <= "1110111";
      when x"B"   => raw <= "1111100";
      when x"C"   => raw <= "0111001";
      when x"D"   => raw <= "1011110";
      when x"E"   => raw <= "1111001";
      when x"F"   => raw <= "1110001";
      when others => raw <= "0000000";
    end case;
  end process;

  seg <= (others => '0') when blank = '1' else raw;
end architecture rtl;
