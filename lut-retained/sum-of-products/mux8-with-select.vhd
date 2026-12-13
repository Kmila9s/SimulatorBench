-- Ejerce: multiplexor 8:1 de buses de 4 bits con asignacion concurrente with ... select (suma de productos por bit).
library ieee;
use ieee.std_logic_1164.all;

entity sp_mux8 is
  port (
    sel : in  std_logic_vector(2 downto 0);
    i0, i1, i2, i3, i4, i5, i6, i7 : in std_logic_vector(3 downto 0);
    y   : out std_logic_vector(3 downto 0)
  );
end entity sp_mux8;

architecture rtl of sp_mux8 is
begin
  with sel select y <=
    i0 when "000",
    i1 when "001",
    i2 when "010",
    i3 when "011",
    i4 when "100",
    i5 when "101",
    i6 when "110",
    i7 when others;
end architecture rtl;
