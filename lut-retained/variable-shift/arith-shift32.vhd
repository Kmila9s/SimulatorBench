-- Ejerce: desplazamiento aritmetico/logico a la derecha de 32 bits por cantidad variable de 5 bits (shift_right sobre signed y unsigned).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vs_sra32 is
  port (
    din   : in  std_logic_vector(31 downto 0);
    shamt : in  std_logic_vector(4 downto 0);
    arith : in  std_logic;
    dout  : out std_logic_vector(31 downto 0)
  );
end entity vs_sra32;

architecture rtl of vs_sra32 is
  signal n : natural range 0 to 31;
begin
  n <= to_integer(unsigned(shamt));

  dout <= std_logic_vector(shift_right(signed(din), n)) when arith = '1'
          else std_logic_vector(shift_right(unsigned(din), n));
end architecture rtl;
